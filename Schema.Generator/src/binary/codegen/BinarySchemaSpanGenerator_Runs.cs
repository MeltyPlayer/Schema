using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.codegen.emitters;
using schema.binary.parser;
using schema.binary.steps;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen;

internal static partial class BinarySchemaSpanGenerator {
  private static bool TryGetScalarStep_(
      IBinaryStep step,
      out ISchemaValueMember vm,
      out SchemaPrimitiveType wireType,
      out IPrimitiveMemberType primMt,
      out int size) {
    while (step is MemberTrackingBinaryStep { Children.Count: 1 } tracking) {
      step = tracking.Children[0];
    }

    if (step is MemberBinaryStep { Member: ISchemaValueMember member } &&
        !member.IsSkipped &&
        !member.IsPosition &&
        TryGetFixedScalarByteSize_(member.MemberType, out wireType, out primMt!, out size)) {
      vm = member;
      return true;
    }

    vm = null!;
    wireType = default;
    primMt = null!;
    size = 0;
    return false;
  }

  private static void EmitReadScalarRun_(
      ISourceWriter sw,
      List<ScalarRunItem> run,
      int totalBytes,
      string targetPrefix,
      Endianness? staticEndian,
      ref int runId) {
    var sliceVar = $"_rs{runId++}";
    var revExpr = GetReverseExpr_(staticEndian, isReader: true);
    var needsRev = false;
    foreach (var item in run) {
      if (item.ByteSize > 1) {
        needsRev = true;
        break;
      }
    }

    sw.EnterBlock($"if (!sr.TryConsumeSpan({totalBytes}, out var {sliceVar}))");
    EmitFailReturn_(sw, targetPrefix);
    sw.ExitBlock();

    string? revVar = null;
    if (needsRev) {
      revVar = $"_rev{runId}";
      if (run.Count > 1) {
        sw.WriteLine($"var {revVar} = {revExpr};");
      } else {
        revVar = revExpr;
      }
    }

    foreach (var item in run) {
      var readMethod = GetSpanReadMethodName_(item.WirePrimitiveType);
      var revArg = item.ByteSize > 1 ? $", {revVar}" : "";
      var rawReadExpr = $"SchemaSpanReader.{readMethod}({sliceVar}, {item.OffsetInRun}{revArg})";

      string finalExpr;
      if (item.MemberType.NullIf is { } nullIf) {
        var rawVar = $"_raw_{runId++}";
        if (nullIf.IsBoolSentinel) {
          sw.WriteLine($"var {rawVar} = ({rawReadExpr}) != 0;");
        } else {
          sw.WriteLine($"var {rawVar} = {rawReadExpr};");
        }
        finalExpr = PrimitiveCodegen.FormatNullIfDecodedExpr_(item.MemberType, nullIf, rawVar);
      } else {
        finalExpr = FormatScalarReadValueExpr_(rawReadExpr, item.MemberType);
      }

      var targetExpr = CodegenFormatting.FormatMemberAccess(item.Member.Name, targetPrefix);
      if (item.MemberType.IsReadOnly) {
        sw.EnterBlock($"if (({finalExpr}) != {targetExpr})");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
      } else {
        sw.WriteLine($"{targetExpr} = {finalExpr};");
      }
    }
  }

  private static bool TryGetWriteScalarStep_(
      IBinaryStep step,
      IReadOnlyDictionary<string, long> constantFixups,
      out ISchemaValueMember vm,
      out SchemaPrimitiveType wireType,
      out IPrimitiveMemberType primMt,
      out int size,
      out long? constVal) {
    while (step is MemberTrackingBinaryStep { Children.Count: 1 } tracking) {
      step = tracking.Children[0];
    }

    if (step is MemberBinaryStep { Member: ISchemaValueMember member } &&
        !member.IsSkipped &&
        !member.IsPosition &&
        !(member.MemberType is IIntegerMemberType { PointerToAttribute.NullValue: not null }) &&
        TryGetFixedScalarByteSize_(member.MemberType, out wireType, out primMt!, out size)) {
      vm = member;
      constVal = constantFixups.TryGetValue(member.Name, out var cf) ? cf : null;
      return true;
    }

    vm = null!;
    wireType = default;
    primMt = null!;
    size = 0;
    constVal = null;
    return false;
  }

  private static void EmitWriteScalarRun_(
      ISourceWriter sw,
      List<ScalarRunItem> run,
      int totalBytes,
      Endianness? staticEndian,
      ref int runId) {
    var sliceVar = $"_ws{runId++}";
    var revExpr = GetReverseExpr_(staticEndian, isReader: false);
    var needsRev = false;
    foreach (var item in run) {
      if (item.ByteSize > 1) {
        needsRev = true;
        break;
      }
    }

    sw.WriteLine($"var {sliceVar} = sw.AllocateSpan({totalBytes});");
    string? revVar = null;
    if (needsRev) {
      revVar = $"_rev{runId}";
      if (run.Count > 1) {
        sw.WriteLine($"var {revVar} = {revExpr};");
      } else {
        revVar = revExpr;
      }
    }

    foreach (var item in run) {
      var writeMethod = GetSpanWriteMethodName_(item.WirePrimitiveType);

      string valueExpr;
      if (item.ConstantFixupValue is { } cf) {
        valueExpr = FormatConstantScalarArg_(item.WirePrimitiveType, cf);
      } else if (item.MemberType.NullIf is { } nullIf) {
        var memberAccess = $"this.{item.Member.Name.EscapeKeyword()}";
        valueExpr = PrimitiveCodegen.FormatNullIfWireWriteArg_(
            item.MemberType,
            nullIf,
            memberAccess,
            $"_nullIfV_{runId++}");
      } else if (item.MemberType is IIntegerMemberType { HasValueFlags.Count: > 0 } flagIntMt) {
        var flagsVar = $"_flags_{runId++}";
        PrimitiveCodegen.EmitHasValueFlagComputation(
            sw,
            flagIntMt,
            $"this.{item.Member.Name.EscapeKeyword()}",
            "this.",
            flagsVar);
        var csharpInt = SchemaGeneratorUtil.GetTypeName(item.WirePrimitiveType.AsNumberType());
        valueExpr = $"({csharpInt}) ({flagsVar})";
      } else {
        string memberAccess;
        if (item.MemberType is IIntegerMemberType intMt) {
          if (intMt.LengthOfStringMembers.Count == 1) {
            memberAccess = CodegenFormatting.GetStringLengthAccessor(intMt.LengthOfStringMembers[0], "");
          } else if (intMt.LengthOfSequenceMembers.Count == 1) {
            memberAccess = CodegenFormatting.GetSequenceLengthAccessor(intMt.LengthOfSequenceMembers[0], "");
          } else if (intMt.ByteLengthOfSequenceMembers.Count == 1) {
            memberAccess = CodegenFormatting.GetSequenceByteLengthAccessor(intMt.ByteLengthOfSequenceMembers[0], "");
          } else if (intMt.HasValueTargets.Count == 1) {
            var t = intMt.HasValueTargets[0];
            memberAccess = $"this.{CodegenFormatting.FormatEscapedMemberPath(t.Member.Name)} {(t.ExpectNull ? "== null" : "!= null")}";
          } else {
            memberAccess = item.MemberType.IsNullable
                ? $"this.{item.Member.Name.EscapeKeyword()}.Value"
                : $"this.{item.Member.Name.EscapeKeyword()}";
          }
        } else {
          memberAccess = item.MemberType.IsNullable
              ? $"this.{item.Member.Name.EscapeKeyword()}.Value"
              : $"this.{item.Member.Name.EscapeKeyword()}";
        }

        if (item.MemberType.PrimitiveType == SchemaPrimitiveType.Boolean ||
            item.MemberType is IIntegerMemberType { HasValueTargets.Count: > 0 }) {
          var csharpInt = SchemaGeneratorUtil.GetTypeName(item.WirePrimitiveType.AsNumberType());
          valueExpr = $"({csharpInt}) (({memberAccess}) ? 1 : 0)";
        } else if (item.MemberType.PrimitiveType == SchemaPrimitiveType.Enum) {
          var csharpInt = SchemaGeneratorUtil.GetTypeName(item.WirePrimitiveType.AsNumberType());
          valueExpr = $"({csharpInt}) ({memberAccess})";
        } else {
          var csharpInt = SchemaGeneratorUtil.GetTypeName(item.WirePrimitiveType.AsNumberType());
          valueExpr = item.MemberType is IIntegerMemberType {
                          LengthOfStringMembers.Count: > 0
                      } or IIntegerMemberType {
                          LengthOfSequenceMembers.Count: > 0
                      } or IIntegerMemberType {
                          ByteLengthOfSequenceMembers.Count: > 0
                      }
              ? $"({csharpInt}) ({memberAccess})"
              : memberAccess;
        }
      }

      var revArg = item.ByteSize > 1 ? $", {revVar}" : "";
      sw.WriteLine(
          $"SchemaSpanWriter.{writeMethod}({sliceVar}, {item.OffsetInRun}, {valueExpr}{revArg});");
    }
  }

  private static string FormatScalarReadValueExpr_(
      string rawReadExpr,
      IPrimitiveMemberType primType) {
    if (primType.PrimitiveType == SchemaPrimitiveType.Boolean) {
      return $"({rawReadExpr}) != 0";
    }
    if (primType.PrimitiveType == SchemaPrimitiveType.Enum) {
      return $"({primType.EnumQualifiedName}) ({rawReadExpr})";
    }
    return rawReadExpr;
  }

  private static string FormatConstantScalarArg_(
      SchemaPrimitiveType wireType,
      long cf)
    => wireType switch {
        SchemaPrimitiveType.Byte   => $"(byte) {cf}",
        SchemaPrimitiveType.SByte  => $"(sbyte) {cf}",
        SchemaPrimitiveType.Int16  => $"(short) {cf}",
        SchemaPrimitiveType.UInt16 => $"(ushort) {cf}",
        SchemaPrimitiveType.Int32  => $"{cf}",
        SchemaPrimitiveType.UInt32 => $"{cf}u",
        SchemaPrimitiveType.Int64  => $"{cf}L",
        SchemaPrimitiveType.UInt64 => $"{cf}UL",
        _                          => $"{cf}",
    };

  private static void EmitReadScalarLeafRun_(
      ISourceWriter sw,
      IReadOnlyList<(string LocalName, SchemaPrimitiveType WireType, IPrimitiveMemberType PrimType, int Size, int Offset)> scalarRun,
      int totalBytes,
      string targetPrefix,
      string revExpr,
      ref int runId) {
    var sliceVar = $"_ts{runId++}";
    sw.EnterBlock($"if (!sr.TryConsumeSpan({totalBytes}, out var {sliceVar}))");
    EmitFailReturn_(sw, targetPrefix);
    sw.ExitBlock();

    var revVar = GetRunRevVar_(sw, scalarRun.Any(s => s.Size > 1), scalarRun.Count > 1, revExpr, "_trv", ref runId);
    foreach (var s in scalarRun) {
      var readMethod = GetSpanReadMethodName_(s.WireType);
      var revArg = s.Size > 1 ? $", {revVar}" : "";
      var rawRead = $"SchemaSpanReader.{readMethod}({sliceVar}, {s.Offset}{revArg})";
      sw.WriteLine($"var {s.LocalName} = {FormatScalarReadValueExpr_(rawRead, s.PrimType)};");
    }
  }

  private static void EmitWriteScalarLeafRun_(
      ISourceWriter sw,
      IReadOnlyList<(string AccessExpr, SchemaPrimitiveType WireType, IPrimitiveMemberType PrimType, int Size, int Offset)> scalarRun,
      int totalBytes,
      string revExpr,
      ref int runId) {
    var spanVar = $"_ws{runId++}";
    sw.WriteLine($"var {spanVar} = sw.AllocateSpan({totalBytes});");

    var revVar = GetRunRevVar_(sw, scalarRun.Any(s => s.Size > 1), scalarRun.Count > 1, revExpr, "_wrv", ref runId);
    foreach (var s in scalarRun) {
      var writeMethod = GetSpanWriteMethodName_(s.WireType);
      var revArg = s.Size > 1 ? $", {revVar}" : "";
      var csharpInt = SchemaGeneratorUtil.GetTypeName(s.WireType.AsNumberType());
      string valExpr;
      if (s.PrimType.PrimitiveType == SchemaPrimitiveType.Boolean) {
        valExpr = $"({csharpInt}) ({s.AccessExpr} ? 1 : 0)";
      } else if (s.PrimType.PrimitiveType == SchemaPrimitiveType.Enum) {
        valExpr = $"({csharpInt}) {s.AccessExpr}";
      } else {
        valExpr = s.AccessExpr;
      }
      sw.WriteLine($"SchemaSpanWriter.{writeMethod}({spanVar}, {s.Offset}, {valExpr}{revArg});");
    }
  }

  private static string GetRunRevVar_(
      ISourceWriter sw,
      bool needsRev,
      bool cacheLocal,
      string revExpr,
      string prefix,
      ref int runId) {
    if (!needsRev || !cacheLocal) {
      return revExpr;
    }
    var revVar = $"{prefix}{runId++}";
    sw.WriteLine($"var {revVar} = {revExpr};");
    return revVar;
  }
}

