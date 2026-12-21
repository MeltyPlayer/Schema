using System;
using System.Collections.Generic;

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
      var readMethod = item.WirePrimitiveType switch {
          SchemaPrimitiveType.Byte   => "ReadByte",
          SchemaPrimitiveType.SByte  => "ReadSByte",
          SchemaPrimitiveType.Int16  => "ReadInt16",
          SchemaPrimitiveType.UInt16 => "ReadUInt16",
          SchemaPrimitiveType.Int32  => "ReadInt32",
          SchemaPrimitiveType.UInt32 => "ReadUInt32",
          SchemaPrimitiveType.Int64  => "ReadInt64",
          SchemaPrimitiveType.UInt64 => "ReadUInt64",
          SchemaPrimitiveType.Single => "ReadSingle",
          SchemaPrimitiveType.Double => "ReadDouble",
          _                          => throw new ArgumentOutOfRangeException(),
      };
      var revArg = item.ByteSize > 1 ? $", {revVar}" : "";
      var rawReadExpr = $"SchemaSpanReader.{readMethod}({sliceVar}, {item.OffsetInRun}{revArg})";

      string finalExpr;
      if (item.MemberType.PrimitiveType == SchemaPrimitiveType.Boolean) {
        finalExpr = $"({rawReadExpr}) != 0";
      } else if (item.MemberType.PrimitiveType == SchemaPrimitiveType.Enum) {
        finalExpr = $"({item.MemberType.EnumQualifiedName}) ({rawReadExpr})";
      } else {
        finalExpr = rawReadExpr;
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
      var writeMethod = item.WirePrimitiveType switch {
          SchemaPrimitiveType.Byte   => "WriteByte",
          SchemaPrimitiveType.SByte  => "WriteSByte",
          SchemaPrimitiveType.Int16  => "WriteInt16",
          SchemaPrimitiveType.UInt16 => "WriteUInt16",
          SchemaPrimitiveType.Int32  => "WriteInt32",
          SchemaPrimitiveType.UInt32 => "WriteUInt32",
          SchemaPrimitiveType.Int64  => "WriteInt64",
          SchemaPrimitiveType.UInt64 => "WriteUInt64",
          SchemaPrimitiveType.Single => "WriteSingle",
          SchemaPrimitiveType.Double => "WriteDouble",
          _                          => throw new ArgumentOutOfRangeException(),
      };

      string valueExpr;
      if (item.ConstantFixupValue is { } cf) {
        valueExpr = item.WirePrimitiveType switch {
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
      } else {
        string memberAccess;
        if (item.MemberType is IIntegerMemberType intMt) {
          if (intMt.LengthOfStringMembers.Count == 1) {
            memberAccess = CodegenFormatting.GetStringLengthAccessor(intMt.LengthOfStringMembers[0], "");
          } else if (intMt.LengthOfSequenceMembers.Count == 1) {
            memberAccess = CodegenFormatting.GetSequenceLengthAccessor(intMt.LengthOfSequenceMembers[0], "");
          } else if (intMt.ByteLengthOfSequenceMembers.Count == 1) {
            memberAccess = CodegenFormatting.GetSequenceByteLengthAccessor(intMt.ByteLengthOfSequenceMembers[0], "");
          } else if (intMt.HasValueMembers.Count == 1) {
            memberAccess = $"this.{CodegenFormatting.FormatEscapedMemberPath(intMt.HasValueMembers[0].Name)} != null";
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
            item.MemberType is IIntegerMemberType { HasValueMembers.Count: > 0 }) {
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
}

