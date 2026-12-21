using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.analysis;
using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.steps;
using schema.binary.codegen.emitters;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen;

internal static partial class BinarySchemaSpanGenerator {
  private static void EmitWriteFast_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      IReadOnlyDictionary<string, long> constantFixups) {
    var newPrefix = container.BaseHidesSpanWrite ? "new " : "";
    sw.EnterBlock($"public {newPrefix}void WriteFast(ref SchemaSpanWriter sw)");
    var runId = 0;
    int? knownOffset = 0;
    EmitWriteStepList_(sw, steps, null, constantFixups, ref runId, ref knownOffset);
    sw.ExitBlock();
  }

  private static void EmitWriteStepList_(
      ISourceWriter sw,
      IReadOnlyList<IBinaryStep> steps,
      Endianness? staticEndian,
      IReadOnlyDictionary<string, long> constantFixups,
      ref int runId,
      ref int? knownOffset) {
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
        if (knownOffset != null) {
          knownOffset += totalBytes;
        }
        i = j;
        continue;
      }

      EmitSingleWriteStep_(sw, steps[i], staticEndian, constantFixups, ref runId, ref knownOffset);
      i++;
    }
  }

  private static void EmitSingleWriteStep_(
      ISourceWriter sw,
      IBinaryStep step,
      Endianness? staticEndian,
      IReadOnlyDictionary<string, long> constantFixups,
      ref int runId,
      ref int? knownOffset) {
    switch (step) {
      case MemberTrackingBinaryStep or ValidateMemberBinaryStep
          or ClearMemberBinaryStep: {
        if (step is IGroupBinaryStep g) {
          EmitWriteStepList_(sw, g.Children, staticEndian, constantFixups, ref runId, ref knownOffset);
        }
        break;
      }
      case CaptureContainerStartBinaryStep: {
        break;
      }
      case SkipToPositionBinaryStep skipStep: {
        SpanFastPathClassifier.TryAdvanceStaticSkipStep(skipStep, ref knownOffset, out var gapBytes);
        if (gapBytes > 0) {
          sw.WriteLine($"sw.WriteRepeated(0x{skipStep.FillByte:X2}, {gapBytes});");
        }
        break;
      }
      case FixedSizeBinaryStep fixedStep: {
        SpanFastPathClassifier.TryAdvanceStaticFixedSizeStep(fixedStep, ref knownOffset, out var tailBytes);
        if (tailBytes > 0) {
          sw.WriteLine($"sw.WriteRepeated(0x{fixedStep.FillByte:X2}, {tailBytes});");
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
              ref runId,
              ref knownOffset);
          sw.WriteLine($"sw.SetEndianness({prevEndVar});");
        } else {
          EmitWriteStepList_(
              sw,
              endStep.Children,
              null,
              constantFixups,
              ref runId,
              ref knownOffset);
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
              ref runId,
              ref knownOffset);
          sw.WriteLine($"sw.SetEndianness({prevEndVar});");
        } else {
          EmitWriteStepList_(
              sw,
              memberEndStep.Children,
              null,
              constantFixups,
              ref runId,
              ref knownOffset);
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
        knownOffset = null;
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
        knownOffset = null;
        break;
      }
      case PadStartBinaryStep padStart: {
        sw.WriteLine($"sw.WriteRepeated(0x{padStart.FillByte:X2}, {padStart.Count});");
        SpanFastPathClassifier.AdvanceNonGroupSpanOffset(padStart, ref knownOffset);
        break;
      }
      case PadEndBinaryStep padEnd: {
        sw.WriteLine($"sw.WriteRepeated(0x{padEnd.FillByte:X2}, {padEnd.Count});");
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
          sw.WriteLine($"sw.WriteBytes({arg});");
        }
        SpanFastPathClassifier.AdvanceNonGroupSpanOffset(expStep, ref knownOffset);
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
        SpanFastPathClassifier.AdvanceNonGroupSpanOffset(writeLenStep, ref knownOffset);
        break;
      }
      case NullableGuardBinaryStep nullGuard: {
        sw.EnterBlock($"if (this.{nullGuard.MemberName.EscapeKeyword()} != null)");
        EmitWriteStepList_(sw, nullGuard.Children, staticEndian, constantFixups, ref runId, ref knownOffset);
        sw.ExitBlock();
        break;
      }
      case IfBinarySteps ifStep: {
        int? branchOffset = knownOffset;
        var member = ifStep.Member;
        var memberAccess = $"this.{member.Name.EscapeKeyword()}";
        if (!ifStep.IsNotEof && ifStep.Attribute?.SourceType == IfSourceType.ImmediateValue) {
          sw.WriteLine(
              $"sw.WriteBool(IntegerType.{ifStep.Attribute.ImmediateBooleanType}, {memberAccess} != null);");
        }
        if (member.MemberType.IsNullable) {
          sw.EnterBlock($"if ({memberAccess} != null)");
        }
        EmitWriteStepList_(sw, ifStep.TrueChildren, staticEndian, constantFixups, ref runId, ref branchOffset);
        if (member.MemberType.IsNullable) {
          sw.ExitBlock();
        }
        knownOffset = null;
        break;
      }
      case MemberBinaryStep { Member: ISchemaValueMember vm }: {
        if (vm.IsSkipped || vm.IsPosition) {
          break;
        }
        EmitWriteNonScalarMember_(sw, vm, staticEndian, constantFixups, ref runId);
        SpanFastPathClassifier.AdvanceMemberSpanOffset(vm, ref knownOffset);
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
          $"{PrimitiveCodegen.FormatConstantWriteCall(intType, nullVal, "sw")};");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine(
          $"{PrimitiveCodegen.FormatConstantWriteCall(intType, cf, "sw")};");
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
        var ksAccess = ks.IsNullable ? $"{memberAccess}.Value" : memberAccess;
        sw.WriteLine($"var {kVar} = {ksAccess};");
        sw.WriteLine($"sw.Write{SchemaGeneratorUtil.GetKnownStructName(ks.KnownStruct)}(in {kVar}, {revExpr});");
        break;
      }
      case IContainerMemberType cm: {
        var cmAccess = cm.IsStruct && cm.IsNullable ? $"{memberAccess}.Value" : memberAccess;
        if (cm.BitFieldBackingType is { } bfBacking) {
          var intLabel = SchemaGeneratorUtil.GetIntLabel(bfBacking);
          var bfRevExpr = cm.BulkFixedEndianness is { } bfe
              ? (bfe == Endianness.BigEndian ? "BitConverter.IsLittleEndian" : "!BitConverter.IsLittleEndian")
              : revExpr;
          var size = SizeUtil.GetSize(bfBacking);
          var sVar = $"_wbf{runId++}";
          sw.WriteLine($"var {sVar} = sw.AllocateSpan({size});");
          var revArg = size > 1 ? $", {bfRevExpr}" : "";
          sw.WriteLine($"SchemaSpanWriter.Write{intLabel}({sVar}, 0, {cmAccess}.RawValue{revArg});");
          break;
        }
        sw.WriteLine($"{cmAccess}.WriteFast(ref sw);");
        break;
      }
      case ITupleMemberType tuple: {
        var tupleAccess = tuple.IsNullable ? $"{memberAccess}.Value" : memberAccess;
        EmitWriteTupleSpan_(sw, tuple, tupleAccess, staticEndian, ref runId);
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
        } else if (elType is ITupleMemberType tEl) {
          sw.EnterBlock($"foreach (var _e in {loopWriteTarget})");
          EmitWriteTupleSpan_(sw, tEl, "_e", staticEndian, ref runId);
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

  private static void EmitWriteTupleSpan_(
      ISourceWriter sw,
      ITupleMemberType tuple,
      string tupleValueExpr,
      Endianness? staticEndian,
      ref int runId) {
    var rootVar = $"_wtv{runId++}";
    sw.WriteLine($"var {rootVar} = {tupleValueExpr};");

    var leaves = new List<(IMemberType MemberType, string AccessExpr)>();
    CollectWriteTupleLeaves_(tuple, rootVar, leaves);

    var revExpr = GetReverseExpr_(staticEndian, isReader: false);
    var i = 0;
    while (i < leaves.Count) {
      if (TryGetFixedScalarByteSize_(leaves[i].MemberType, out var firstWire, out var firstPrim, out var firstSize)) {
        var scalarRun = new List<(string AccessExpr, SchemaPrimitiveType WireType, IPrimitiveMemberType PrimType, int Size, int Offset)> {
            (leaves[i].AccessExpr, firstWire, firstPrim!, firstSize, 0),
        };
        var totalBytes = firstSize;
        var j = i + 1;
        while (j < leaves.Count &&
               TryGetFixedScalarByteSize_(leaves[j].MemberType, out var nextWire, out var nextPrim, out var nextSize)) {
          scalarRun.Add((leaves[j].AccessExpr, nextWire, nextPrim!, nextSize, totalBytes));
          totalBytes += nextSize;
          j++;
        }

        var spanVar = $"_ws{runId++}";
        sw.WriteLine($"var {spanVar} = sw.AllocateSpan({totalBytes});");

        var needsRev = false;
        foreach (var s in scalarRun) {
          if (s.Size > 1) {
            needsRev = true;
            break;
          }
        }
        var revVar = revExpr;
        if (needsRev && scalarRun.Count > 1) {
          revVar = $"_wrv{runId++}";
          sw.WriteLine($"var {revVar} = {revExpr};");
        }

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

        i = j;
        continue;
      }

      var leaf = leaves[i++];
      switch (leaf.MemberType) {
        case IStringType str: {
          if (str.LengthSourceType == StringCountType.NullTerminated) {
            sw.WriteLine($"sw.WriteNullTerminatedString({leaf.AccessExpr}, TextEncoding.{str.EncodingType});");
          } else {
            sw.WriteLine(
                $"sw.WriteStringWithExactByteCount({leaf.AccessExpr}, {checked((int) str.ConstLength)}, TextEncoding.{str.EncodingType}, {CodegenFormatting.FormatCharLiteral(str.PadChar)});");
          }
          break;
        }
        case IKnownStructMemberType ks: {
          var kVar = $"_wk{runId++}";
          sw.WriteLine($"var {kVar} = {leaf.AccessExpr};");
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
            sw.WriteLine($"SchemaSpanWriter.Write{intLabel}({sVar}, 0, {leaf.AccessExpr}.RawValue{revArg});");
          } else {
            sw.WriteLine($"{leaf.AccessExpr}.WriteFast(ref sw);");
          }
          break;
        }
      }
    }
  }

  private static void CollectWriteTupleLeaves_(
      ITupleMemberType tuple,
      string parentExpr,
      List<(IMemberType MemberType, string AccessExpr)> leaves) {
    foreach (var elem in tuple.Elements) {
      var elemAccess = $"{parentExpr}.{elem.Name.EscapeKeyword()}";
      if (elem.MemberType is ITupleMemberType nestedTuple) {
        CollectWriteTupleLeaves_(nestedTuple, elemAccess, leaves);
      } else {
        leaves.Add((elem.MemberType!, elemAccess));
      }
    }
  }
}
