using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.steps;
using schema.binary.text.emitters;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.text;

internal static class BinarySchemaSpanGenerator {
  public static void EmitSpanMembers(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      int? containerSize,
      bool eligibleRead,
      bool eligibleWrite,
      IReadOnlyDictionary<string, long> constantFixups) {
    if (!eligibleRead && !eligibleWrite) {
      return;
    }

    var typeName = container.Type.FullTypeKey;

    if (eligibleRead) {
      if (container.ReadNewModel is { UsesReadNewConstruction: true } readNew) {
        EmitReadNewFast_(sw, container, steps, readNew);
      } else {
        EmitMutableReadFast_(sw, container, steps);
        sw.WriteLine("");
        sw.EnterBlock(
            $"public static bool TryReadFast(ref SchemaSpanReader sr, out {typeName} value)");
        sw.WriteLine($"var _v = new {typeName}();");
        sw.EnterBlock("if (!_v.TryReadFast(ref sr))");
        sw.WriteLine("value = default!;");
        sw.WriteLine("return false;");
        sw.ExitBlock();
        sw.WriteLine("value = _v;");
        foreach (var member in container.Members) {
      if (member is ISchemaValueMember { IsSkipped: false, IsPosition: true } roPos &&
          roPos.MemberType.IsReadOnly) {
        var cleanName = roPos.Name.TrimStart('@');
        sw.EnterBlock(
            $"if (_posAssert_{cleanName} is {{ }} _expectedPos_{cleanName} && _expectedPos_{cleanName} != value.{roPos.Name.EscapeKeyword()})");
        sw.WriteLine("return false;");
        sw.ExitBlock();
      }
    }
    sw.WriteLine("return true;");
        sw.ExitBlock();
      }
    }

    if (eligibleWrite) {
      if (eligibleRead) {
        sw.WriteLine("");
      }

      var sizeExpr = containerSize != null && !ContainsAlignmentStep_(steps)
          ? $"{containerSize.Value}"
          : "null";
      var writeNewPrefix = container.BaseHidesSpanWrite ? "new " : "";
      sw.WriteLine($"public {writeNewPrefix}int? FastStaticByteSize => {sizeExpr};");
      sw.WriteLine("");
      EmitWriteFast_(sw, container, steps, constantFixups);
    }
  }

  private static bool ContainsAlignmentStep_(IReadOnlyList<IBinaryStep> steps) {
    foreach (var step in steps) {
      switch (step) {
        case AlignStartBinaryStep or AlignEndBinaryStep:
          return true;
        case IfBinarySteps ifStep:
          if (ContainsAlignmentStep_(ifStep.TrueChildren) ||
              ContainsAlignmentStep_(ifStep.FalseChildren)) {
            return true;
          }
          break;
        case IGroupBinaryStep g:
          if (ContainsAlignmentStep_(g.Children)) {
            return true;
          }
          break;
      }
    }
    return false;
  }

  public static void AppendInterfaceImplementations(
      ref string declarationHeader,
      IBinarySchemaContainer container,
      bool eligibleRead,
      bool eligibleWrite) {
    var ifaces = new List<string>(3);
    if (eligibleRead) {
      if (container.ReadNewModel is not { UsesReadNewConstruction: true }) {
        ifaces.Add("ISchemaSpanFastMutableReadable");
      }
      ifaces.Add($"ISchemaSpanFastReadable<{container.Type.FullTypeKey}>");
    }
    if (eligibleWrite) {
      ifaces.Add("ISchemaSpanFastWritable");
    }

    if (ifaces.Count > 0) {
      declarationHeader = $"{declarationHeader} : {string.Join(", ", ifaces)}";
    }
  }

  private static void EmitMutableReadFast_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps) {
    var newPrefix = container.BaseHidesSpanRead ? "new " : "";
    sw.EnterBlock($"public {newPrefix}bool TryReadFast(ref SchemaSpanReader sr)");
    var runId = 0;
    EmitReadStepList_(sw, steps, "this.", null, ref runId);
    foreach (var member in container.Members) {
      if (member is ISchemaValueMember { IsSkipped: false, IsPosition: true } roPos &&
          roPos.MemberType.IsReadOnly) {
        var cleanName = roPos.Name.TrimStart('@');
        sw.EnterBlock(
            $"if (_posAssert_{cleanName} is {{ }} _expectedPos_{cleanName} && _expectedPos_{cleanName} != value.{roPos.Name.EscapeKeyword()})");
        sw.WriteLine("return false;");
        sw.ExitBlock();
      }
    }
    sw.WriteLine("return true;");
    sw.ExitBlock();
  }

  private static void EmitReadNewFast_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      ReadNewModel readNew) {
    sw.EnterBlock(
        $"public static bool TryReadFast(ref SchemaSpanReader sr, out {container.Type.FullTypeKey} value)");
    foreach (var member in container.Members) {
      if (member is not ISchemaValueMember { IsSkipped: false } vm ||
          string.IsNullOrEmpty(vm.MemberTypeQualifiedName)) {
        continue;
      }

      if (vm.IsPosition && vm.MemberType.IsReadOnly) {
        sw.WriteLine($"long? _posAssert_{vm.Name.TrimStart('@')} = null;");
        continue;
      }

      var initExpr = vm.MemberType is ISequenceMemberType {
                         SequenceType: SequenceType.MUTABLE_LIST,
                         IsNullable: false,
                     } listSeq
          ? $"new {listSeq.NonNullableQualifiedName}()"
          : "default!";
      sw.WriteLine(
          $"{vm.MemberTypeQualifiedName} _m_{vm.Name.TrimStart('@')} = {initExpr};");
    }

    var runId = 0;
    EmitReadStepList_(sw, steps, "_m_", null, ref runId, forReadNew: true);

    var ctorArgs = string.Join(
        ", ",
        readNew.ConstructorParams.Select(p => $"_m_{p.MemberName.TrimStart('@')}"));
    var createExpr = $"new {container.Type.FullTypeKey}({ctorArgs})";
    if (readNew.InitializerMemberNames.Count == 0) {
      sw.WriteLine($"value = {createExpr};");
    } else {
      sw.EnterBlock($"value = {createExpr}");
      foreach (var initName in readNew.InitializerMemberNames) {
        sw.WriteLine($"{initName.EscapeKeyword()} = _m_{initName.TrimStart('@')},");
      }
      sw.ExitBlock(";");
    }
    foreach (var member in container.Members) {
      if (member is ISchemaValueMember { IsSkipped: false, IsPosition: true } roPos &&
          roPos.MemberType.IsReadOnly) {
        var cleanName = roPos.Name.TrimStart('@');
        sw.EnterBlock(
            $"if (_posAssert_{cleanName} is {{ }} _expectedPos_{cleanName} && _expectedPos_{cleanName} != value.{roPos.Name.EscapeKeyword()})");
        sw.WriteLine("return false;");
        sw.ExitBlock();
      }
    }
    sw.WriteLine("return true;");
    sw.ExitBlock();
  }

  private static void EmitWriteFast_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      IReadOnlyDictionary<string, long> constantFixups) {
    var newPrefix = container.BaseHidesSpanWrite ? "new " : "";
    sw.EnterBlock($"public {newPrefix}void WriteFast(ref SchemaSpanWriter sw)");
    var runId = 0;
    EmitWriteStepList_(sw, steps, null, constantFixups, ref runId);
    sw.ExitBlock();
  }

  private readonly record struct ScalarRunItem(
      ISchemaValueMember Member,
      SchemaPrimitiveType WirePrimitiveType,
      IPrimitiveMemberType MemberType,
      int ByteSize,
      int OffsetInRun,
      long? ConstantFixupValue = null);

  private static bool TryGetFixedScalarByteSize_(
      IMemberType mt,
      out SchemaPrimitiveType wireType,
      out IPrimitiveMemberType? primMt,
      out int byteSize) {
    wireType = default;
    primMt = mt as IPrimitiveMemberType;
    byteSize = 0;
    if (primMt == null) {
      return false;
    }

    if (primMt.PrimitiveType is SchemaPrimitiveType.Boolean or SchemaPrimitiveType.Enum) {
      wireType = primMt.UseAltFormat
          ? primMt.AltFormat.AsPrimitiveType()
          : SchemaPrimitiveType.Byte;
    } else {
      wireType = primMt.PrimitiveType;
    }

    byteSize = wireType switch {
        SchemaPrimitiveType.Byte or SchemaPrimitiveType.SByte => 1,
        SchemaPrimitiveType.Int16 or SchemaPrimitiveType.UInt16 => 2,
        SchemaPrimitiveType.Int32 or SchemaPrimitiveType.UInt32 or SchemaPrimitiveType.Single => 4,
        SchemaPrimitiveType.Int64 or SchemaPrimitiveType.UInt64 or SchemaPrimitiveType.Double => 8,
        _ => 0,
    };
    return byteSize > 0;
  }

  private static string GetReverseExpr_(Endianness? staticEndian, bool isReader) {
    if (staticEndian is { } fe) {
      return fe == Endianness.BigEndian
          ? "BitConverter.IsLittleEndian"
          : "!BitConverter.IsLittleEndian";
    }
    return isReader
        ? "sr.IsOppositeEndiannessOfSystem"
        : "sw.IsOppositeEndiannessOfSystem";
  }

  private static void EmitReadStepList_(
      ISourceWriter sw,
      IReadOnlyList<IBinaryStep> steps,
      string targetPrefix,
      Endianness? staticEndian,
      ref int runId,
      bool forReadNew = false) {
    var i = 0;
    while (i < steps.Count) {
      if (TryGetScalarStep_(steps[i], out var firstVm, out var firstWire, out var firstPrim, out var firstSize)) {
        var run = new List<ScalarRunItem> { new(firstVm, firstWire, firstPrim, firstSize, 0) };
        var totalBytes = firstSize;
        var j = i + 1;
        while (j < steps.Count &&
               TryGetScalarStep_(steps[j], out var nextVm, out var nextWire, out var nextPrim, out var nextSize)) {
          run.Add(new(nextVm, nextWire, nextPrim, nextSize, totalBytes));
          totalBytes += nextSize;
          j++;
        }

        EmitReadScalarRun_(sw, run, totalBytes, targetPrefix, staticEndian, ref runId);
        i = j;
        continue;
      }

      EmitSingleReadStep_(sw, steps[i], targetPrefix, staticEndian, ref runId, forReadNew);
      i++;
    }
  }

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

  private static void EmitSingleReadStep_(
      ISourceWriter sw,
      IBinaryStep step,
      string targetPrefix,
      Endianness? staticEndian,
      ref int runId,
      bool forReadNew) {
    switch (step) {
      case MemberTrackingBinaryStep or ValidateMemberBinaryStep
          or WriteSequenceImmediateLengthBinaryStep: {
        if (step is IGroupBinaryStep g) {
          EmitReadStepList_(sw, g.Children, targetPrefix, staticEndian, ref runId, forReadNew);
        }
        break;
      }
      case ContainerEndiannessBinaryStep endStep: {
        if (endStep.Endianness.StaticEndianness is { } stepEndian) {
          var prevEndVar = $"_prevEnd{runId++}";
          sw.WriteLine($"var {prevEndVar} = sr.Endianness;");
          sw.WriteLine($"sr.SetEndianness({SchemaGeneratorUtil.GetEndiannessName(stepEndian)});");
          EmitReadStepList_(
              sw,
              endStep.Children,
              targetPrefix,
              stepEndian,
              ref runId,
              forReadNew);
          sw.WriteLine($"sr.SetEndianness({prevEndVar});");
        } else {
          EmitReadStepList_(
              sw,
              endStep.Children,
              targetPrefix,
              null,
              ref runId,
              forReadNew);
        }
        break;
      }
      case MemberEndiannessBinaryStep memberEndStep: {
        if (memberEndStep.Endianness.StaticEndianness is { } stepEndian) {
          var prevEndVar = $"_prevEnd{runId++}";
          sw.WriteLine($"var {prevEndVar} = sr.Endianness;");
          sw.WriteLine($"sr.SetEndianness({SchemaGeneratorUtil.GetEndiannessName(stepEndian)});");
          EmitReadStepList_(
              sw,
              memberEndStep.Children,
              targetPrefix,
              stepEndian,
              ref runId,
              forReadNew);
          sw.WriteLine($"sr.SetEndianness({prevEndVar});");
        } else {
          EmitReadStepList_(
              sw,
              memberEndStep.Children,
              targetPrefix,
              null,
              ref runId,
              forReadNew);
        }
        break;
      }
      case AlignStartBinaryStep alignStartStep: {
        var selfAccessor = targetPrefix == "_m_" ? "_m_" : "this";
        var alignExpr = alignStartStep.Attribute.Method switch {
            AlignSourceType.Const       => $"{alignStartStep.Attribute.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(
                alignStartStep.Attribute.OtherMember!,
                selfAccessor),
        };
        sw.EnterBlock($"if (!sr.TryAlign({alignExpr}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        break;
      }
      case AlignEndBinaryStep alignEndStep: {
        var selfAccessor = targetPrefix == "_m_" ? "_m_" : "this";
        var alignExpr = alignEndStep.Attribute.Method switch {
            AlignSourceType.Const       => $"{alignEndStep.Attribute.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(
                alignEndStep.Attribute.OtherMember!,
                selfAccessor),
        };
        sw.EnterBlock($"if (!sr.TryAlign({alignExpr}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        break;
      }
      case PadStartBinaryStep padStart: {
        sw.EnterBlock($"if (!sr.TrySkip({padStart.Count}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        break;
      }
      case PadEndBinaryStep padEnd: {
        sw.EnterBlock($"if (!sr.TrySkip({padEnd.Count}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        break;
      }
      case FixedExpectationBinaryStep expStep: {
        if (PrimitiveCodegen.TryGetExpectationRawBytes(
                expStep.Expectation,
                out var rawBytes,
                out var utf8Lit) &&
            rawBytes.Length > 0) {
          var arg = utf8Lit ?? $"[{string.Join(", ", rawBytes.Select(b => $"0x{b:X2}"))}]";
          sw.EnterBlock($"if (!sr.TryAssertBytes({arg}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
        }
        break;
      }
      case ClearMemberBinaryStep clearMemberBinaryStep: {
        var member = clearMemberBinaryStep.Member;
        var clearExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);

        if (member.MemberType.IsNullable) {
          sw.WriteLine($"{clearExpr} = null;");
        } else {
          switch (member.MemberType) {
            case IPrimitiveMemberType:
            case IContainerMemberType or IKnownStructMemberType or IGenericMemberType: {
              sw.WriteLine($"{clearExpr} = default;");
              break;
            }
            case IStringType stringType: {
              var defaultValue = stringType.IsNullable ? "null" : "\"\"";
              sw.WriteLine($"{clearExpr} = {defaultValue};");
              break;
            }
            case ISequenceMemberType clearSeqType: {
              if (clearSeqType.SequenceType == SequenceType.IMMUTABLE_ARRAY) {
                sw.WriteLine(
                    $"{clearExpr} = System.Collections.Immutable.ImmutableArray<{clearSeqType.ElementQualifiedName}>.Empty;");
              } else if (clearSeqType.SequenceType == SequenceType.MEMORY) {
                sw.WriteLine(
                    $"{clearExpr} = Memory<{clearSeqType.ElementQualifiedName}>.Empty;");
              } else if (clearSeqType.SequenceType == SequenceType.READ_ONLY_MEMORY) {
                sw.WriteLine(
                    $"{clearExpr} = ReadOnlyMemory<{clearSeqType.ElementQualifiedName}>.Empty;");
              } else {
                SequenceCodegen.EmitResizeArray(
                    sw,
                    member,
                    "0",
                    targetPrefix == "_m_" ? clearExpr : null);
              }
              break;
            }
          }
        }
        break;
      }
      case IfBinarySteps ifStep: {
        if (ifStep.IsNotEof) {
          sw.EnterBlock("if (!sr.Eof)");
          EmitReadStepList_(sw, ifStep.TrueChildren, targetPrefix, staticEndian, ref runId, forReadNew);
          sw.ExitBlock();
          if (ifStep.FalseChildren.Count > 0) {
            sw.EnterBlock("else");
            EmitReadStepList_(sw, ifStep.FalseChildren, targetPrefix, staticEndian, ref runId, forReadNew);
            sw.ExitBlock();
          }
          break;
        }

        var attr = ifStep.Attribute!;
        if (attr.SourceType == IfSourceType.ImmediateValue) {
          var condVar = $"_if{runId++}";
          sw.EnterBlock($"if (!sr.TryReadBool(IntegerType.{attr.ImmediateBooleanType}, out var {condVar}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
          sw.EnterBlock($"if ({condVar})");
          EmitReadStepList_(sw, ifStep.TrueChildren, targetPrefix, staticEndian, ref runId, forReadNew);
          sw.ExitBlock();
          if (ifStep.FalseChildren.Count > 0) {
            sw.EnterBlock("else");
            EmitReadStepList_(sw, ifStep.FalseChildren, targetPrefix, staticEndian, ref runId, forReadNew);
            sw.ExitBlock();
          }
        } else if (attr.SourceType == IfSourceType.OtherMember) {
          var cond = CodegenFormatting.FormatIfCondition(attr, targetPrefix);
          sw.EnterBlock($"if ({cond})");
          EmitReadStepList_(sw, ifStep.TrueChildren, targetPrefix, staticEndian, ref runId, forReadNew);
          sw.ExitBlock();
          if (ifStep.FalseChildren.Count > 0) {
            sw.EnterBlock("else");
            EmitReadStepList_(sw, ifStep.FalseChildren, targetPrefix, staticEndian, ref runId, forReadNew);
            sw.ExitBlock();
          }
        }
        break;
      }
      case MemberBinaryStep { Member: ISchemaValueMember vm }: {
        if (vm.IsSkipped) {
          break;
        }
        if (vm.IsPosition) {
          var posTarget = CodegenFormatting.FormatMemberAccess(vm.Name, targetPrefix);
          if (vm.MemberType.IsReadOnly) {
            if (targetPrefix == "_m_") {
              sw.WriteLine($"_posAssert_{vm.Name.TrimStart('@')} = sr.StreamPosition;");
            } else {
              sw.EnterBlock($"if (sr.StreamPosition != {posTarget})");
              EmitFailReturn_(sw, targetPrefix);
              sw.ExitBlock();
            }
          } else {
            sw.WriteLine($"{posTarget} = sr.StreamPosition;");
          }
          break;
        }
        EmitReadNonScalarMember_(sw, vm, targetPrefix, staticEndian, ref runId);
        break;
      }
    }
  }

  private static void EmitReadNonScalarMember_(
      ISourceWriter sw,
      ISchemaValueMember vm,
      string targetPrefix,
      Endianness? staticEndian,
      ref int runId) {
    var targetExpr = CodegenFormatting.FormatMemberAccess(vm.Name, targetPrefix);
    var revExpr = GetReverseExpr_(staticEndian, isReader: true);

    switch (vm.MemberType) {
      case IStringType str: {
        var strVar = $"_str{runId++}";
        if (str.LengthSourceType == StringCountType.NullTerminated) {
          sw.EnterBlock(
              $"if (!sr.TryReadNullTerminatedString(TextEncoding.{str.EncodingType}, out var {strVar}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
        } else {
          sw.EnterBlock(
              $"if (!sr.TryReadStringWithExactByteCount({checked((int) str.ConstLength)}, TextEncoding.{str.EncodingType}, {CodegenFormatting.FormatCharLiteral(str.PadChar)}, {(str.TrimPadding ? "true" : "false")}, out var {strVar}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
        }
        sw.WriteLine($"{targetExpr} = {strVar};");
        break;
      }
      case IKnownStructMemberType ks: {
        var kVar = $"_ks{runId++}";
        var method = $"TryRead{SchemaGeneratorUtil.GetKnownStructName(ks.KnownStruct)}";
        sw.EnterBlock($"if (!sr.{method}(out var {kVar}, {revExpr}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        sw.WriteLine($"{targetExpr} = {kVar};");
        break;
      }
      case IContainerMemberType cm: {
        if (cm.BitFieldBackingType is { } bfBacking) {
          var rawVar = $"_bf{runId++}";
          var intLabel = SchemaGeneratorUtil.GetIntLabel(bfBacking);
          var bfRevExpr = cm.BulkFixedEndianness is { } bfe
              ? (bfe == Endianness.BigEndian ? "BitConverter.IsLittleEndian" : "!BitConverter.IsLittleEndian")
              : revExpr;
          var size = SizeUtil.GetSize(bfBacking);
          sw.EnterBlock($"if (!sr.TryConsumeSpan({size}, out var _s{rawVar}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
          var revArg = size > 1 ? $", {bfRevExpr}" : "";
          var rawRead = $"SchemaSpanReader.Read{intLabel}(_s{rawVar}, 0{revArg})";
          sw.WriteLine(
              $"{targetExpr} = new {cm.NonNullableQualifiedName} {{ RawValue = {rawRead} }};");
          break;
        }

        if (!cm.ImplementsInstanceRead || cm.IsNullable || targetPrefix == "_m_") {
          var cVar = $"_c{runId++}";
          sw.EnterBlock(
              $"if (!{cm.NonNullableQualifiedName}.TryReadFast(ref sr, out var {cVar}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
          sw.WriteLine($"{targetExpr} = {cVar};");
        } else if (cm.IsStruct) {
          var cVar = $"_c{runId++}";
          sw.WriteLine($"var {cVar} = {targetExpr};");
          sw.EnterBlock($"if (!{cVar}.TryReadFast(ref sr))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
          sw.WriteLine($"{targetExpr} = {cVar};");
        } else {
          if (!cm.IsReadOnly) {
            sw.WriteLine($"{targetExpr} ??= new {cm.NonNullableQualifiedName}();");
          }
          sw.EnterBlock($"if (!{targetExpr}.TryReadFast(ref sr))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
        }
        break;
      }
      case ISequenceMemberType seq: {
        EmitReadSequence_(sw, vm, seq, targetExpr, targetPrefix, revExpr, ref runId);
        break;
      }
    }
  }

  private static void EmitReadSequence_(
      ISourceWriter sw,
      ISchemaValueMember vm,
      ISequenceMemberType seq,
      string targetExpr,
      string targetPrefix,
      string revExpr,
      ref int runId) {
    var selfPrefix = targetPrefix == "_m_" ? "_m_" : "this.";
    var elemBytes = seq.IsByteLength &&
                    SizeUtil.TryGetSizeOfType(seq.ElementType, out var fb) &&
                    fb > 0
        ? fb
        : 1;

    var countVar = $"_cnt{runId++}";
    if (seq.LengthSourceType == SequenceCountType.ConstLength) {
      var effective = seq.IsByteLength ? seq.ConstLength / (uint) elemBytes : seq.ConstLength;
      sw.WriteLine($"var {countVar} = {effective};");
    } else if (seq.LengthSourceType == SequenceCountType.ImmediateValue) {
      var label = SchemaGeneratorUtil.GetIntLabel(seq.ImmediateLengthType);
      sw.EnterBlock($"if (!sr.TryRead{label}(out var _rawLen{countVar}))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
      var lenExpr = elemBytes > 1 ? $"checked((int) (_rawLen{countVar} / {elemBytes}))" : $"checked((int) _rawLen{countVar})";
      if (elemBytes > 1) {
        sw.EnterBlock($"if (_rawLen{countVar} % {elemBytes} != 0)");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
      }
      sw.WriteLine($"var {countVar} = {lenExpr};");
    } else if (seq.LengthSourceType == SequenceCountType.OtherMember) {
      var lenPath = seq.LengthMember!.Name.StartsWith("_") || selfPrefix == "_m_"
          ? CodegenFormatting.FormatMemberAccess(seq.LengthMember.Name, selfPrefix)
          : $"this.{seq.LengthMember.Name.EscapeKeyword()}";
      if (elemBytes > 1) {
        sw.EnterBlock($"if (({lenPath}) % {elemBytes} != 0)");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
      }
      var lenExpr = elemBytes > 1 ? $"checked((int) (({lenPath}) / {elemBytes}))" : $"checked((int) ({lenPath}))";
      sw.WriteLine($"var {countVar} = {lenExpr};");
    } else {
      // UntilEndOfStream
      SizeUtil.TryGetSizeOfType(seq.ElementType, out var uSize);
      sw.WriteLine($"var {countVar} = sr.Remaining / {uSize};");
    }

    var isImmutableArray = seq.SequenceType == SequenceType.IMMUTABLE_ARRAY;
    var isTempArray = isImmutableArray || seq.SequenceType == SequenceType.READ_ONLY_MEMORY;
    var tempTarget = isTempArray ? $"_arr{countVar}" : targetExpr;
    var isUnmanaged = SequenceCodegen.IsUnmanagedSequenceElement(seq);

    if (seq.SequenceType == SequenceType.MUTABLE_ARRAY) {
      var helper = isUnmanaged ? "AllocateOrReuseUnmanagedArray" : "AllocateOrReuseArray";
      sw.WriteLine($"{targetExpr} = SequencesUtil.{helper}({targetExpr}, {countVar});");
    } else if (isTempArray) {
      var alloc = isUnmanaged
          ? $"SequencesUtil.AllocateUninitializedArray<{seq.ElementQualifiedName}>({countVar})"
          : $"new {seq.ElementQualifiedName}[{countVar}]";
      sw.WriteLine($"var {tempTarget} = {alloc};");
    } else if (seq.SequenceType == SequenceType.MEMORY) {
      var alloc = isUnmanaged
          ? $"SequencesUtil.AllocateUninitializedArray<{seq.ElementQualifiedName}>({countVar})"
          : $"new {seq.ElementQualifiedName}[{countVar}]";
      sw.WriteLine($"{targetExpr} = {alloc};");
    } else if (seq.SequenceType == SequenceType.MUTABLE_LIST) {
      if (isUnmanaged || seq.ElementType is IContainerMemberType { ImplementsInstanceRead: false, HasStaticReadNew: true } or IStringType) {
        sw.WriteLine($"SequencesUtil.PrepareListForOverwrite({targetExpr}, {countVar});");
      } else {
        sw.WriteLine($"SequencesUtil.ResizeSequenceInPlace({targetExpr}, {countVar});");
      }
    }

    string spanExpr = seq.SequenceType == SequenceType.MEMORY
        ? $"{tempTarget}.Span"
        : $"{tempTarget}.AsSpan()";

    var elType = seq.ElementType;
    if (TryGetFixedScalarByteSize_(elType, out var elWire, out var elPrim, out var elSize) &&
        (elPrim!.PrimitiveType is not (SchemaPrimitiveType.Boolean or SchemaPrimitiveType.Enum) ||
         (elPrim.PrimitiveType == SchemaPrimitiveType.Enum &&
          elPrim.EnumUnderlyingByteSize == elSize))) {
      sw.EnterBlock($"if (!sr.TryReadPrimitives({spanExpr}, {revExpr}))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
    } else if (elPrim?.PrimitiveType == SchemaPrimitiveType.Boolean && elSize == 1) {
      sw.EnterBlock($"if (!sr.TryReadBools({spanExpr}))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
    } else if (elType is IKnownStructMemberType) {
      sw.EnterBlock($"if (!sr.TryReadUnmanagedStructs({spanExpr}, 4, {revExpr}))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
    } else if (elType is IContainerMemberType {
                   BulkStructKind: not parser.BulkStructKind.NONE,
               } bulkEl) {
      if (bulkEl.BulkStructKind == parser.BulkStructKind.MIXED_WIDTH) {
        sw.EnterBlock($"if (!({revExpr}))");
        sw.EnterBlock($"if (!sr.TryReadUnmanagedStructs({spanExpr}, 1, false))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        sw.ExitBlock();
        sw.EnterBlock("else");
        EmitContainerLoopReadFast_(sw, seq, spanExpr, countVar, targetPrefix);
        sw.ExitBlock();
      } else if (bulkEl.BulkFixedEndianness is { } fixedEndian) {
        sw.EnterBlock(
            $"if (!sr.TryReadFixedEndianUnmanagedStructs({spanExpr}, {bulkEl.BulkComponentStride}, {SchemaGeneratorUtil.GetEndiannessName(fixedEndian)}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
      } else {
        sw.EnterBlock(
            $"if (!sr.TryReadUnmanagedStructs({spanExpr}, {bulkEl.BulkComponentStride}, {revExpr}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
      }
    } else if (elType is IContainerMemberType cEl) {
      var loopTarget = isTempArray
          ? tempTarget
          : (cEl.IsStruct && cEl.ImplementsInstanceRead
              ? spanExpr
              : (seq.SequenceType is SequenceType.MUTABLE_ARRAY or SequenceType.MUTABLE_LIST ? targetExpr : spanExpr));
      EmitContainerElementLoop_(sw, cEl, seq.ElementNonNullableQualifiedName, loopTarget, countVar, targetPrefix);
    } else if (elType is IStringType sEl) {
      var loopTarget = isTempArray
          ? tempTarget
          : (seq.SequenceType is SequenceType.MUTABLE_ARRAY or SequenceType.MUTABLE_LIST ? targetExpr : spanExpr);
      sw.EnterBlock($"for (var i = 0; i < {countVar}; ++i)");
      if (sEl.LengthSourceType == StringCountType.NullTerminated) {
        sw.EnterBlock($"if (!sr.TryReadNullTerminatedString(TextEncoding.{sEl.EncodingType}, out var _se))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
      } else {
        sw.EnterBlock(
            $"if (!sr.TryReadStringWithExactByteCount({checked((int) sEl.ConstLength)}, TextEncoding.{sEl.EncodingType}, {CodegenFormatting.FormatCharLiteral(sEl.PadChar)}, {(sEl.TrimPadding ? "true" : "false")}, out var _se))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
      }
      sw.WriteLine($"{loopTarget}[i] = _se;");
      sw.ExitBlock();
    } else {
      var id = runId++;
      var dstSpanVar = $"_bd{id}";
      var esVar = $"_es{id}";
      sw.EnterBlock($"if (!sr.TryConsumeSpan(checked({countVar} * {elSize}), out var {esVar}))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
      sw.WriteLine($"var {dstSpanVar} = {spanExpr};");
      var revArg = "";
      if (elSize > 1) {
        var revVar = $"_brv{id}";
        sw.WriteLine($"var {revVar} = {revExpr};");
        revArg = $", {revVar}";
      }
      sw.EnterBlock($"for (int i = 0, _o = 0; i < {countVar}; ++i, _o += {elSize})");
      var rm = elWire switch {
          SchemaPrimitiveType.Byte   => "ReadByte",
          SchemaPrimitiveType.SByte  => "ReadSByte",
          SchemaPrimitiveType.Int16  => "ReadInt16",
          SchemaPrimitiveType.UInt16 => "ReadUInt16",
          SchemaPrimitiveType.Int32  => "ReadInt32",
          SchemaPrimitiveType.UInt32 => "ReadUInt32",
          SchemaPrimitiveType.Int64  => "ReadInt64",
          SchemaPrimitiveType.UInt64 => "ReadUInt64",
          _                          => throw new ArgumentOutOfRangeException(),
      };
      var expr = $"SchemaSpanReader.{rm}({esVar}, _o{revArg})";
      var valExpr = elPrim!.PrimitiveType == SchemaPrimitiveType.Boolean
          ? $"({expr}) != 0"
          : $"({elPrim.EnumQualifiedName}) ({expr})";
      sw.WriteLine($"{dstSpanVar}[i] = {valExpr};");
      sw.ExitBlock();
    }

    if (isImmutableArray) {
      sw.WriteLine($"{targetExpr} = SequencesUtil.MoveToImmutableArray({tempTarget});");
    } else if (seq.SequenceType == SequenceType.READ_ONLY_MEMORY) {
      sw.WriteLine($"{targetExpr} = {tempTarget};");
    }
  }

  private static void EmitContainerLoopReadFast_(
      ISourceWriter sw,
      ISequenceMemberType seq,
      string spanExpr,
      string countVar,
      string targetPrefix) {
    var cEl = (IContainerMemberType) seq.ElementType;
    EmitContainerElementLoop_(sw, cEl, seq.ElementNonNullableQualifiedName, spanExpr, countVar, targetPrefix);
  }

  private static void EmitContainerElementLoop_(
      ISourceWriter sw,
      IContainerMemberType cEl,
      string elemQualifiedName,
      string indexableTarget,
      string countVar,
      string targetPrefix) {
    sw.EnterBlock($"for (var i = 0; i < {countVar}; ++i)");
    if (!cEl.ImplementsInstanceRead) {
      sw.EnterBlock($"if (!{elemQualifiedName}.TryReadFast(ref sr, out var _ce))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
      sw.WriteLine($"{indexableTarget}[i] = _ce;");
    } else if (cEl.IsStruct) {
      sw.WriteLine($"ref var _e = ref {indexableTarget}[i];");
      sw.EnterBlock("if (!_e.TryReadFast(ref sr))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
    } else {
      sw.WriteLine($"var _e = {indexableTarget}[i];");
      sw.EnterBlock("if (_e == null)");
      sw.WriteLine($"_e = new {elemQualifiedName}();");
      sw.WriteLine($"{indexableTarget}[i] = _e;");
      sw.ExitBlock();
      sw.EnterBlock("if (!_e.TryReadFast(ref sr))");
      EmitFailReturn_(sw, targetPrefix);
      sw.ExitBlock();
    }
    sw.ExitBlock();
  }

  private static void EmitWriteStepList_(
      ISourceWriter sw,
      IReadOnlyList<IBinaryStep> steps,
      Endianness? staticEndian,
      IReadOnlyDictionary<string, long> constantFixups,
      ref int runId) {
    var i = 0;
    while (i < steps.Count) {
      if (TryGetWriteScalarStep_(
              steps[i],
              constantFixups,
              out var vm,
              out var wire,
              out var prim,
              out var size,
              out var constVal)) {
        var run = new List<ScalarRunItem> { new(vm, wire, prim, size, 0, constVal) };
        var totalBytes = size;
        var j = i + 1;
        while (j < steps.Count &&
               TryGetWriteScalarStep_(
                   steps[j],
                   constantFixups,
                   out var nvm,
                   out var nwire,
                   out var nprim,
                   out var nsize,
                   out var nconst)) {
          run.Add(new(nvm, nwire, nprim, nsize, totalBytes, nconst));
          totalBytes += nsize;
          j++;
        }

        EmitWriteScalarRun_(sw, run, totalBytes, staticEndian, ref runId);
        i = j;
        continue;
      }

      EmitSingleWriteStep_(sw, steps[i], staticEndian, constantFixups, ref runId);
      i++;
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

  private static void EmitSingleWriteStep_(
      ISourceWriter sw,
      IBinaryStep step,
      Endianness? staticEndian,
      IReadOnlyDictionary<string, long> constantFixups,
      ref int runId) {
    switch (step) {
      case MemberTrackingBinaryStep or ValidateMemberBinaryStep
          or ClearMemberBinaryStep: {
        if (step is IGroupBinaryStep g) {
          EmitWriteStepList_(sw, g.Children, staticEndian, constantFixups, ref runId);
        }
        break;
      }
      case ContainerEndiannessBinaryStep endStep: {
        if (endStep.Endianness.StaticEndianness is { } stepEndian) {
          var prevEndVar = $"_prevEnd{runId++}";
          sw.WriteLine($"var {prevEndVar} = sw.Endianness;");
          sw.WriteLine($"sw.SetEndianness({SchemaGeneratorUtil.GetEndiannessName(stepEndian)});");
          EmitWriteStepList_(
              sw,
              endStep.Children,
              stepEndian,
              constantFixups,
              ref runId);
          sw.WriteLine($"sw.SetEndianness({prevEndVar});");
        } else {
          EmitWriteStepList_(
              sw,
              endStep.Children,
              null,
              constantFixups,
              ref runId);
        }
        break;
      }
      case MemberEndiannessBinaryStep memberEndStep: {
        if (memberEndStep.Endianness.StaticEndianness is { } stepEndian) {
          var prevEndVar = $"_prevEnd{runId++}";
          sw.WriteLine($"var {prevEndVar} = sw.Endianness;");
          sw.WriteLine($"sw.SetEndianness({SchemaGeneratorUtil.GetEndiannessName(stepEndian)});");
          EmitWriteStepList_(
              sw,
              memberEndStep.Children,
              stepEndian,
              constantFixups,
              ref runId);
          sw.WriteLine($"sw.SetEndianness({prevEndVar});");
        } else {
          EmitWriteStepList_(
              sw,
              memberEndStep.Children,
              null,
              constantFixups,
              ref runId);
        }
        break;
      }
      case AlignStartBinaryStep alignStartStep: {
        var alignExpr = alignStartStep.Attribute.Method switch {
            AlignSourceType.Const       => $"{alignStartStep.Attribute.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(
                alignStartStep.Attribute.OtherMember!,
                "this"),
        };
        var fillArg = alignStartStep.Attribute.FillByte != 0
            ? $", 0x{alignStartStep.Attribute.FillByte:X2}"
            : "";
        sw.WriteLine($"sw.Align({alignExpr}{fillArg});");
        break;
      }
      case AlignEndBinaryStep alignEndStep: {
        var alignExpr = alignEndStep.Attribute.Method switch {
            AlignSourceType.Const       => $"{alignEndStep.Attribute.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(
                alignEndStep.Attribute.OtherMember!,
                "this"),
        };
        var fillArg = alignEndStep.Attribute.FillByte != 0
            ? $", 0x{alignEndStep.Attribute.FillByte:X2}"
            : "";
        sw.WriteLine($"sw.Align({alignExpr}{fillArg});");
        break;
      }
      case PadStartBinaryStep padStart: {
        sw.WriteLine($"sw.WriteRepeated(0x{padStart.FillByte:X2}, {padStart.Count});");
        break;
      }
      case PadEndBinaryStep padEnd: {
        sw.WriteLine($"sw.WriteRepeated(0x{padEnd.FillByte:X2}, {padEnd.Count});");
        break;
      }
      case FixedExpectationBinaryStep expStep: {
        if (PrimitiveCodegen.TryGetExpectationRawBytes(
                expStep.Expectation,
                out var rawBytes,
                out var utf8Lit) &&
            rawBytes.Length > 0) {
          var arg = utf8Lit ?? $"[{string.Join(", ", rawBytes.Select(b => $"0x{b:X2}"))}]";
          sw.WriteLine($"sw.WriteBytes({arg});");
        }
        break;
      }
      case WriteSequenceImmediateLengthBinaryStep writeLenStep: {
        var seqType = writeLenStep.SequenceMemberType;
        var memberAccess = $"this.{writeLenStep.Member.Name.EscapeKeyword()}.{seqType.LengthName}";
        var eb = 1;
        var lenExpr = seqType.IsByteLength &&
                      SizeUtil.TryGetSizeOfType(seqType.ElementType, out eb) &&
                      eb > 1
            ? $"({memberAccess} * {eb})"
            : memberAccess;
        var csharpInt = SchemaGeneratorUtil.GetTypeName(seqType.ImmediateLengthType.AsNumberType());
        var label = SchemaGeneratorUtil.GetIntLabel(seqType.ImmediateLengthType);
        sw.WriteLine($"sw.Write{label}(({csharpInt}) ({lenExpr}));");
        break;
      }
      case NullableGuardBinaryStep nullGuard: {
        sw.EnterBlock($"if (this.{nullGuard.MemberName.EscapeKeyword()} != null)");
        EmitWriteStepList_(sw, nullGuard.Children, staticEndian, constantFixups, ref runId);
        sw.ExitBlock();
        break;
      }
      case IfBinarySteps ifStep: {
        var member = ifStep.Member;
        var memberAccess = $"this.{member.Name.EscapeKeyword()}";
        if (!ifStep.IsNotEof && ifStep.Attribute?.SourceType == IfSourceType.ImmediateValue) {
          sw.WriteLine(
              $"sw.WriteBool(IntegerType.{ifStep.Attribute.ImmediateBooleanType}, {memberAccess} != null);");
        }
        if (member.MemberType.IsNullable) {
          sw.EnterBlock($"if ({memberAccess} != null)");
        }
        EmitWriteStepList_(sw, ifStep.TrueChildren, staticEndian, constantFixups, ref runId);
        if (member.MemberType.IsNullable) {
          sw.ExitBlock();
        }
        break;
      }
      case MemberBinaryStep { Member: ISchemaValueMember vm }: {
        if (vm.IsSkipped || vm.IsPosition) {
          break;
        }
        EmitWriteNonScalarMember_(sw, vm, staticEndian, constantFixups, ref runId);
        break;
      }
    }
  }

  private static void EmitWriteNonScalarMember_(
      ISourceWriter sw,
      ISchemaValueMember vm,
      Endianness? staticEndian,
      IReadOnlyDictionary<string, long> constantFixups,
      ref int runId) {
    var memberAccess = $"this.{vm.Name.EscapeKeyword()}";
    var revExpr = GetReverseExpr_(staticEndian, isReader: false);

    if (vm.MemberType is IIntegerMemberType {
            PointerToAttribute: { NullValue: { } nullVal } ptrAttr
        } intPtrMt &&
        constantFixups.TryGetValue(vm.Name, out var cf)) {
      var intType = (intPtrMt.UseAltFormat
          ? intPtrMt.AltFormat.AsPrimitiveType()
          : intPtrMt.PrimitiveType).AsIntegerType();
      var escapedRawPath = CodegenFormatting.FormatEscapedMemberPath(
          ptrAttr.AccessChainToOtherMember.RawPath);
      sw.EnterBlock($"if (this.{escapedRawPath} == null)");
      sw.WriteLine(
          $"{ConstantFixupResolver.FormatConstantWriteCall(intType, nullVal, "sw")};");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine(
          $"{ConstantFixupResolver.FormatConstantWriteCall(intType, cf, "sw")};");
      sw.ExitBlock();
      return;
    }

    switch (vm.MemberType) {
      case IStringType str: {
        if (str.LengthSourceType == StringCountType.NullTerminated) {
          sw.WriteLine($"sw.WriteNullTerminatedString({memberAccess}, TextEncoding.{str.EncodingType});");
        } else {
          sw.WriteLine(
              $"sw.WriteStringWithExactByteCount({memberAccess}, {checked((int) str.ConstLength)}, TextEncoding.{str.EncodingType}, {CodegenFormatting.FormatCharLiteral(str.PadChar)});");
        }
        break;
      }
      case IKnownStructMemberType ks: {
        var kVar = $"_wk{runId++}";
        sw.WriteLine($"var {kVar} = {memberAccess};");
        sw.WriteLine($"sw.Write{SchemaGeneratorUtil.GetKnownStructName(ks.KnownStruct)}(in {kVar}, {revExpr});");
        break;
      }
      case IContainerMemberType cm: {
        if (cm.BitFieldBackingType is { } bfBacking) {
          var intLabel = SchemaGeneratorUtil.GetIntLabel(bfBacking);
          var bfRevExpr = cm.BulkFixedEndianness is { } bfe
              ? (bfe == Endianness.BigEndian ? "BitConverter.IsLittleEndian" : "!BitConverter.IsLittleEndian")
              : revExpr;
          var size = SizeUtil.GetSize(bfBacking);
          var sVar = $"_wbf{runId++}";
          sw.WriteLine($"var {sVar} = sw.AllocateSpan({size});");
          var revArg = size > 1 ? $", {bfRevExpr}" : "";
          sw.WriteLine($"SchemaSpanWriter.Write{intLabel}({sVar}, 0, {memberAccess}.RawValue{revArg});");
          break;
        }
        sw.WriteLine($"{memberAccess}.WriteFast(ref sw);");
        break;
      }
      case ISequenceMemberType seq: {
        var spanExpr = seq.SequenceType is SequenceType.MUTABLE_ARRAY
                                        or SequenceType.IMMUTABLE_ARRAY
                                        or SequenceType.MUTABLE_LIST
            ? $"{memberAccess}.AsSpan()"
            : $"{memberAccess}.Span";
        var loopWriteTarget = seq.SequenceType == SequenceType.MUTABLE_LIST
            ? memberAccess
            : spanExpr;

        var elType = seq.ElementType;
        if (TryGetFixedScalarByteSize_(elType, out var elWire, out var elPrim, out var elSize) &&
            (elPrim!.PrimitiveType is not (SchemaPrimitiveType.Boolean or SchemaPrimitiveType.Enum) ||
             (elPrim.PrimitiveType == SchemaPrimitiveType.Enum &&
              elPrim.EnumUnderlyingByteSize == elSize))) {
          sw.WriteLine($"sw.WritePrimitives({spanExpr}, {revExpr});");
        } else if (elPrim?.PrimitiveType == SchemaPrimitiveType.Boolean && elSize == 1) {
          sw.WriteLine($"sw.WriteBools({spanExpr});");
        } else if (elType is IKnownStructMemberType) {
          sw.WriteLine($"sw.WriteUnmanagedStructs({spanExpr}, 4, {revExpr});");
        } else if (elType is IContainerMemberType {
                       BulkStructKind: not parser.BulkStructKind.NONE,
                   } bulkEl) {
          if (bulkEl.BulkStructKind == parser.BulkStructKind.MIXED_WIDTH) {
            sw.EnterBlock($"if (!({revExpr}))");
            sw.WriteLine($"sw.WriteUnmanagedStructs({spanExpr}, 1, false);");
            sw.ExitBlock();
            sw.EnterBlock("else");
            sw.EnterBlock($"foreach (var _e in {loopWriteTarget})");
            sw.WriteLine("_e.WriteFast(ref sw);");
            sw.ExitBlock();
            sw.ExitBlock();
          } else if (bulkEl.BulkFixedEndianness is { } fixedEndian) {
            sw.WriteLine(
                $"sw.WriteFixedEndianUnmanagedStructs({spanExpr}, {bulkEl.BulkComponentStride}, {SchemaGeneratorUtil.GetEndiannessName(fixedEndian)});");
          } else {
            sw.WriteLine(
                $"sw.WriteUnmanagedStructs({spanExpr}, {bulkEl.BulkComponentStride}, {revExpr});");
          }
        } else if (elType is IContainerMemberType) {
          sw.EnterBlock($"foreach (var _e in {loopWriteTarget})");
          sw.WriteLine("_e.WriteFast(ref sw);");
          sw.ExitBlock();
        } else if (elType is IStringType sEl) {
          sw.EnterBlock($"foreach (var _e in {loopWriteTarget})");
          if (sEl.LengthSourceType == StringCountType.NullTerminated) {
            sw.WriteLine($"sw.WriteNullTerminatedString(_e, TextEncoding.{sEl.EncodingType});");
          } else {
            sw.WriteLine(
                $"sw.WriteStringWithExactByteCount(_e, {checked((int) sEl.ConstLength)}, TextEncoding.{sEl.EncodingType}, {CodegenFormatting.FormatCharLiteral(sEl.PadChar)});");
          }
          sw.ExitBlock();
        } else {
          var wm = elWire switch {
              SchemaPrimitiveType.Byte   => "WriteByte",
              SchemaPrimitiveType.SByte  => "WriteSByte",
              SchemaPrimitiveType.Int16  => "WriteInt16",
              SchemaPrimitiveType.UInt16 => "WriteUInt16",
              SchemaPrimitiveType.Int32  => "WriteInt32",
              SchemaPrimitiveType.UInt32 => "WriteUInt32",
              SchemaPrimitiveType.Int64  => "WriteInt64",
              SchemaPrimitiveType.UInt64 => "WriteUInt64",
              _                          => throw new ArgumentOutOfRangeException(),
          };
          var id = runId++;
          var srcVar = $"_bs{id}";
          var wsVar = $"_ws{id}";
          sw.WriteLine($"var {srcVar} = {spanExpr};");
          sw.WriteLine($"var {wsVar} = sw.AllocateSpan({srcVar}.Length * {elSize});");
          var revArg = "";
          if (elSize > 1) {
            var revVar = $"_wrev{id}";
            sw.WriteLine($"var {revVar} = {revExpr};");
            revArg = $", {revVar}";
          }
          var csharpInt = SchemaGeneratorUtil.GetTypeName(elWire.AsNumberType());
          sw.EnterBlock($"for (int i = 0, _o = 0; i < {srcVar}.Length; ++i, _o += {elSize})");
          sw.WriteLine($"var _e = {srcVar}[i];");
          string valExpr = elPrim!.PrimitiveType == SchemaPrimitiveType.Boolean
              ? $"({csharpInt}) (_e ? 1 : 0)"
              : $"({csharpInt}) _e";
          sw.WriteLine($"SchemaSpanWriter.{wm}({wsVar}, _o, {valExpr}{revArg});");
          sw.ExitBlock();
        }
        break;
      }
    }
  }

  private static void EmitFailReturn_(ISourceWriter sw, string targetPrefix) {
    if (targetPrefix == "_m_") {
      sw.WriteLine("value = default!;");
    }
    sw.WriteLine("return false;");
  }
}
