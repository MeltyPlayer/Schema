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

internal static partial class BinarySchemaSpanGenerator {
  private static void EmitMutableReadFast_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps) {
    var newPrefix = container.BaseHidesSpanRead ? "new " : "";
    sw.EnterBlock($"public {newPrefix}bool TryReadFast(ref SchemaSpanReader sr)");
    var runId = 0;
    int? knownOffset = 0;
    EmitReadStepList_(sw, steps, "this.", null, ref runId, ref knownOffset);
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
    SharedCodegenHelpers.EmitReadNewLocalDeclarations(
        sw,
        container,
        includeInjectedMembers: false);

    var runId = 0;
    int? knownOffset = 0;
    EmitReadStepList_(sw, steps, "_m_", null, ref runId, ref knownOffset, forReadNew: true);

    SharedCodegenHelpers.EmitReadNewObjectCreation(
        sw,
        container,
        readNew,
        "value = ");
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

  private static void EmitReadStepList_(
      ISourceWriter sw,
      IReadOnlyList<IBinaryStep> steps,
      string targetPrefix,
      Endianness? staticEndian,
      ref int runId,
      ref int? knownOffset,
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
        if (knownOffset != null) {
          knownOffset += totalBytes;
        }
        i = j;
        continue;
      }

      EmitSingleReadStep_(sw, steps[i], targetPrefix, staticEndian, ref runId, ref knownOffset, forReadNew);
      i++;
    }
  }

  private static void EmitSingleReadStep_(
      ISourceWriter sw,
      IBinaryStep step,
      string targetPrefix,
      Endianness? staticEndian,
      ref int runId,
      ref int? knownOffset,
      bool forReadNew) {
    switch (step) {
      case MemberTrackingBinaryStep or ValidateMemberBinaryStep
          or WriteSequenceImmediateLengthBinaryStep: {
        if (step is IGroupBinaryStep g) {
          EmitReadStepList_(sw, g.Children, targetPrefix, staticEndian, ref runId, ref knownOffset, forReadNew);
        } else {
          SpanFastPathClassifier.AdvanceNonGroupSpanOffset(step, ref knownOffset);
        }
        break;
      }
      case CaptureContainerStartBinaryStep: {
        break;
      }
      case SkipToPositionBinaryStep skipStep: {
        SpanFastPathClassifier.TryAdvanceStaticSkipStep(skipStep, ref knownOffset, out var gapBytes);
        if (gapBytes > 0) {
          sw.EnterBlock($"if (!sr.TrySkip({gapBytes}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
        }
        break;
      }
      case FixedSizeBinaryStep fixedStep: {
        SpanFastPathClassifier.TryAdvanceStaticFixedSizeStep(fixedStep, ref knownOffset, out var tailBytes);
        if (tailBytes > 0) {
          sw.EnterBlock($"if (!sr.TrySkip({tailBytes}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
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
              ref knownOffset,
              forReadNew);
          sw.WriteLine($"sr.SetEndianness({prevEndVar});");
        } else {
          EmitReadStepList_(
              sw,
              endStep.Children,
              targetPrefix,
              null,
              ref runId,
              ref knownOffset,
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
              ref knownOffset,
              forReadNew);
          sw.WriteLine($"sr.SetEndianness({prevEndVar});");
        } else {
          EmitReadStepList_(
              sw,
              memberEndStep.Children,
              targetPrefix,
              null,
              ref runId,
              ref knownOffset,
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
        knownOffset = null;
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
        knownOffset = null;
        break;
      }
      case PadStartBinaryStep padStart: {
        sw.EnterBlock($"if (!sr.TrySkip({padStart.Count}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        SpanFastPathClassifier.AdvanceNonGroupSpanOffset(padStart, ref knownOffset);
        break;
      }
      case PadEndBinaryStep padEnd: {
        sw.EnterBlock($"if (!sr.TrySkip({padEnd.Count}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();
        SpanFastPathClassifier.AdvanceNonGroupSpanOffset(padEnd, ref knownOffset);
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
        SpanFastPathClassifier.AdvanceNonGroupSpanOffset(expStep, ref knownOffset);
        break;
      }
      case ClearMemberBinaryStep clearMemberBinaryStep: {
        SharedCodegenHelpers.EmitClearMember(
            sw,
            clearMemberBinaryStep.Member,
            targetPrefix);
        break;
      }
      case IfBinarySteps ifStep: {
        int? branchTrueOffset = knownOffset;
        int? branchFalseOffset = knownOffset;
        if (ifStep.IsNotEof) {
          sw.EnterBlock("if (!sr.Eof)");
          EmitReadStepList_(sw, ifStep.TrueChildren, targetPrefix, staticEndian, ref runId, ref branchTrueOffset, forReadNew);
          sw.ExitBlock();
          if (ifStep.FalseChildren.Count > 0) {
            sw.EnterBlock("else");
            EmitReadStepList_(sw, ifStep.FalseChildren, targetPrefix, staticEndian, ref runId, ref branchFalseOffset, forReadNew);
            sw.ExitBlock();
          }
          knownOffset = branchTrueOffset != null && branchTrueOffset == branchFalseOffset ? branchTrueOffset : null;
          break;
        }

        var attr = ifStep.Attribute!;
        if (attr.SourceType == IfSourceType.ImmediateValue) {
          var condVar = $"_if{runId++}";
          sw.EnterBlock($"if (!sr.TryReadBool(IntegerType.{attr.ImmediateBooleanType}, out var {condVar}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
          sw.EnterBlock($"if ({condVar})");
          EmitReadStepList_(sw, ifStep.TrueChildren, targetPrefix, staticEndian, ref runId, ref branchTrueOffset, forReadNew);
          sw.ExitBlock();
          if (ifStep.FalseChildren.Count > 0) {
            sw.EnterBlock("else");
            EmitReadStepList_(sw, ifStep.FalseChildren, targetPrefix, staticEndian, ref runId, ref branchFalseOffset, forReadNew);
            sw.ExitBlock();
          }
        } else if (attr.SourceType == IfSourceType.OtherMember) {
          var cond = CodegenFormatting.FormatIfCondition(attr, targetPrefix);
          sw.EnterBlock($"if ({cond})");
          EmitReadStepList_(sw, ifStep.TrueChildren, targetPrefix, staticEndian, ref runId, ref branchTrueOffset, forReadNew);
          sw.ExitBlock();
          if (ifStep.FalseChildren.Count > 0) {
            sw.EnterBlock("else");
            EmitReadStepList_(sw, ifStep.FalseChildren, targetPrefix, staticEndian, ref runId, ref branchFalseOffset, forReadNew);
            sw.ExitBlock();
          }
        }
        knownOffset = null;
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
        SpanFastPathClassifier.AdvanceMemberSpanOffset(vm, ref knownOffset);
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
      case ITupleMemberType tuple: {
        EmitReadTupleToTarget_(sw, tuple, targetExpr, targetPrefix, revExpr, ref runId);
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
    } else if (elType is ITupleMemberType tEl) {
      var loopTarget = isTempArray
          ? tempTarget
          : (seq.SequenceType is SequenceType.MUTABLE_ARRAY or SequenceType.MUTABLE_LIST ? targetExpr : spanExpr);
      sw.EnterBlock($"for (var i = 0; i < {countVar}; ++i)");
      EmitReadTupleToTarget_(sw, tEl, $"{loopTarget}[i]", targetPrefix, revExpr, ref runId);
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

  private static void EmitReadTupleToTarget_(
      ISourceWriter sw,
      ITupleMemberType tuple,
      string targetExpr,
      string targetPrefix,
      string revExpr,
      ref int runId) {
    var leaves = new List<(IMemberType MemberType, string NonNullableQualifiedName, string LocalName)>();
    var tupleExpr = CollectReadTupleLeaves_(tuple, leaves, ref runId);

    var i = 0;
    while (i < leaves.Count) {
      if (TryGetFixedScalarByteSize_(leaves[i].MemberType, out var firstWire, out var firstPrim, out var firstSize)) {
        var scalarRun = new List<(string LocalName, SchemaPrimitiveType WireType, IPrimitiveMemberType PrimType, int Size, int Offset)> {
            (leaves[i].LocalName, firstWire, firstPrim!, firstSize, 0),
        };
        var totalBytes = firstSize;
        var j = i + 1;
        while (j < leaves.Count &&
               TryGetFixedScalarByteSize_(leaves[j].MemberType, out var nextWire, out var nextPrim, out var nextSize)) {
          scalarRun.Add((leaves[j].LocalName, nextWire, nextPrim!, nextSize, totalBytes));
          totalBytes += nextSize;
          j++;
        }

        var sliceVar = $"_ts{runId++}";
        sw.EnterBlock($"if (!sr.TryConsumeSpan({totalBytes}, out var {sliceVar}))");
        EmitFailReturn_(sw, targetPrefix);
        sw.ExitBlock();

        var needsRev = false;
        foreach (var s in scalarRun) {
          if (s.Size > 1) {
            needsRev = true;
            break;
          }
        }
        var revVar = revExpr;
        if (needsRev && scalarRun.Count > 1) {
          revVar = $"_trv{runId++}";
          sw.WriteLine($"var {revVar} = {revExpr};");
        }

        foreach (var s in scalarRun) {
          var readMethod = GetSpanReadMethodName_(s.WireType);
          var revArg = s.Size > 1 ? $", {revVar}" : "";
          var rawRead = $"SchemaSpanReader.{readMethod}({sliceVar}, {s.Offset}{revArg})";
          string finalExpr;
          if (s.PrimType.PrimitiveType == SchemaPrimitiveType.Boolean) {
            finalExpr = $"({rawRead}) != 0";
          } else if (s.PrimType.PrimitiveType == SchemaPrimitiveType.Enum) {
            finalExpr = $"({s.PrimType.EnumQualifiedName}) ({rawRead})";
          } else {
            finalExpr = rawRead;
          }
          sw.WriteLine($"var {s.LocalName} = {finalExpr};");
        }

        i = j;
        continue;
      }

      var leaf = leaves[i++];
      switch (leaf.MemberType) {
        case IStringType str: {
          if (str.LengthSourceType == StringCountType.NullTerminated) {
            sw.EnterBlock(
                $"if (!sr.TryReadNullTerminatedString(TextEncoding.{str.EncodingType}, out var {leaf.LocalName}))");
            EmitFailReturn_(sw, targetPrefix);
            sw.ExitBlock();
          } else {
            sw.EnterBlock(
                $"if (!sr.TryReadStringWithExactByteCount({checked((int) str.ConstLength)}, TextEncoding.{str.EncodingType}, {CodegenFormatting.FormatCharLiteral(str.PadChar)}, {(str.TrimPadding ? "true" : "false")}, out var {leaf.LocalName}))");
            EmitFailReturn_(sw, targetPrefix);
            sw.ExitBlock();
          }
          break;
        }
        case IKnownStructMemberType ks: {
          var method = $"TryRead{SchemaGeneratorUtil.GetKnownStructName(ks.KnownStruct)}";
          sw.EnterBlock($"if (!sr.{method}(out var {leaf.LocalName}, {revExpr}))");
          EmitFailReturn_(sw, targetPrefix);
          sw.ExitBlock();
          break;
        }
        case IContainerMemberType cm: {
          if (cm.BitFieldBackingType is { } bfBacking) {
            var sVar = $"_bf{runId++}";
            var intLabel = SchemaGeneratorUtil.GetIntLabel(bfBacking);
            var bfRevExpr = cm.BulkFixedEndianness is { } bfe
                ? (bfe == Endianness.BigEndian ? "BitConverter.IsLittleEndian" : "!BitConverter.IsLittleEndian")
                : revExpr;
            var size = SizeUtil.GetSize(bfBacking);
            sw.EnterBlock($"if (!sr.TryConsumeSpan({size}, out var {sVar}))");
            EmitFailReturn_(sw, targetPrefix);
            sw.ExitBlock();
            var revArg = size > 1 ? $", {bfRevExpr}" : "";
            var rawRead = $"SchemaSpanReader.Read{intLabel}({sVar}, 0{revArg})";
            sw.WriteLine(
                $"var {leaf.LocalName} = new {cm.NonNullableQualifiedName} {{ RawValue = {rawRead} }};");
          } else if (!cm.ImplementsInstanceRead) {
            sw.EnterBlock(
                $"if (!{cm.NonNullableQualifiedName}.TryReadFast(ref sr, out var {leaf.LocalName}))");
            EmitFailReturn_(sw, targetPrefix);
            sw.ExitBlock();
          } else {
            sw.WriteLine($"var {leaf.LocalName} = new {cm.NonNullableQualifiedName}();");
            sw.EnterBlock($"if (!{leaf.LocalName}.TryReadFast(ref sr))");
            EmitFailReturn_(sw, targetPrefix);
            sw.ExitBlock();
          }
          break;
        }
      }
    }

    sw.WriteLine($"{targetExpr} = {tupleExpr};");
  }

  private static string CollectReadTupleLeaves_(
      ITupleMemberType tuple,
      List<(IMemberType MemberType, string NonNullableQualifiedName, string LocalName)> leaves,
      ref int runId) {
    var elementExprs = new string[tuple.Elements.Count];
    for (var i = 0; i < tuple.Elements.Count; ++i) {
      var elem = tuple.Elements[i];
      if (elem.MemberType is ITupleMemberType nestedTuple) {
        elementExprs[i] = CollectReadTupleLeaves_(nestedTuple, leaves, ref runId);
      } else {
        var localName = $"_tl{runId++}";
        leaves.Add((elem.MemberType!, elem.NonNullableQualifiedName, localName));
        elementExprs[i] = localName;
      }
    }
    return $"({string.Join(", ", elementExprs)})";
  }
}

