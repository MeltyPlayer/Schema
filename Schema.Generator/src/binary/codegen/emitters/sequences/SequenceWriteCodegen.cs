using System;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.codegen.emitters;

internal static class SequenceWriteCodegen {
  public static void EmitWriteArray(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var sequenceType = target.Kind;

    if (sequenceType.IsISequence()) {
      sw.WriteLine($"{target.Target}.Write({writerName});");
      return;
    }

    if (sequenceMemberType.SwitchOnElements is { } switchOnElements) {
      UnionCodegen.EmitSwitchOnElementsWriteSequence(
          sw,
          sequenceMemberType,
          target.Member,
          switchOnElements,
          target,
          writerName);
      return;
    }

    if (sequenceMemberType.PointersToElements is {
            IsReadOnly: false
        } pointersToElements) {
      PointersToElementsCodegen.EmitWriteArray(
          sw,
          sequenceMemberType,
          target.Member,
          pointersToElements,
          target,
          writerName);
      return;
    }

    if (sequenceMemberType.Until is { IncludeTerminator: true } inclusiveUntil) {
      var arrayLengthName = sequenceMemberType.LengthName;
      sw.EnterBlock();
      sw.WriteLine(
          $"Asserts.True({target.Target}.{arrayLengthName} > 0);");
      sw.WriteLine(
          $"var _last = {target.WriteIndexExpr($"{target.Target}.{arrayLengthName} - 1")};");
      var lastCondExpr =
          CodegenFormatting.FormatUntilCondition(inclusiveUntil, "_last");
      sw.WriteLine($"Asserts.True({lastCondExpr});");
      sw.ExitBlock();
    }

    WriteAllElements_(sw, target, writerName);

    if (sequenceMemberType.Until is { IncludeTerminator: false } exclusiveUntil) {
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      if (!exclusiveUntil.IsPredicate) {
        if (target.ElementType is IPrimitiveMemberType primitiveElementType) {
          sw.WriteLine(
              $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(primitiveElementType, exclusiveUntil.SentinelLiteral!, writerName, target.SelfAccessor)};");
        } else {
          ElementCodegen.EmitWriteElementValue(
              sw,
              target.ElementType,
              writerName,
              exclusiveUntil.SentinelLiteral!,
              $"{target.Target}.{sequenceMemberType.LengthName}",
              selfAccessor: target.SelfAccessor);
        }
      } else {
        sw.EnterBlock();
        var termExpr = exclusiveUntil.IsTerminatorStatic
            ? exclusiveUntil.TerminatorName!
            : $"{target.SelfAccessor}.{exclusiveUntil.TerminatorName}";
        if (exclusiveUntil.IsTerminatorMethod) {
          termExpr += "()";
        }
        sw.WriteLine($"var _term = {termExpr};");
        ElementCodegen.EmitWriteElementValue(
            sw,
            target.ElementType,
            writerName,
            "_term",
            $"{target.Target}.{sequenceMemberType.LengthName}",
            selfAccessor: target.SelfAccessor);
        sw.ExitBlock();
      }
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
    }
  }

  private static void EmitNullSkipCheck_(
      ISourceWriter sw,
      IMemberType elementType,
      string indexedExpr,
      out string elemValueExpr) {
    var isValueTypeElement =
        elementType is IPrimitiveMemberType or IKnownStructMemberType
            or IContainerMemberType { IsStruct: true };
    if (isValueTypeElement) {
      sw.WriteLine($"var _nullableElem = {indexedExpr};");
      sw.EnterBlock("if (_nullableElem == null)");
      sw.WriteLine("continue;");
      sw.ExitBlock();
      sw.WriteLine("var e = _nullableElem.Value;");
    } else {
      sw.WriteLine($"var e = {indexedExpr};");
      sw.EnterBlock("if (e == null)");
      sw.WriteLine("continue;");
      sw.ExitBlock();
    }
    elemValueExpr = "e";
  }

  private static void EmitWriteParallelPointers_(
      ISourceWriter sw,
      SequenceTarget target,
      IIntegerMemberType elemInt,
      IPointerToAttribute ptrAttr,
      string writerName) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var writeType = elemInt.UseAltFormat
        ? elemInt.AltFormat.AsPrimitiveType()
        : elemInt.PrimitiveType;
    var writeIntType = writeType.AsIntegerType();

    var accessChain = ptrAttr.AccessChainToOtherMember;
    var selfPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);
    var targetSeqExpr = CodegenFormatting.FormatMemberAccess(
        accessChain.RawPath,
        selfPrefix);
    var targetCountExpr = $"{targetSeqExpr}.{ptrAttr.TargetSequenceLengthName!}";

    if (sequenceMemberType.IsLengthConst) {
      sw.WriteLine(
          $"Asserts.Equal({sequenceMemberType.ConstLength}, {targetCountExpr});");
    }

    var targetHops = accessChain.ParentScopeHops;
    var hopsArg = targetHops > 0 ? $", {targetHops}" : "";
    var extraPtrArgs = "";
    if (ptrAttr.BytesPerUnit != 1) {
      extraPtrArgs += $", bytesPerUnit: {ptrAttr.BytesPerUnit}";
    }
    if (ptrAttr.OffsetBias != 0) {
      extraPtrArgs += $", offsetBias: {ptrAttr.OffsetBias}";
    }
    if (ptrAttr.PointerOrigin != 0) {
      extraPtrArgs += $", pointerOrigin: {ptrAttr.PointerOrigin}";
    }
    extraPtrArgs += ", targetElementIndex: i";

    string nonNullCall;
    var pathLiteral = CodegenFormatting.FormatStringLiteral(accessChain.Path);
    if (ptrAttr.SelfRelative) {
      nonNullCall =
          $"{writerName}.WritePointerToMemberRelativeToSelf(IntegerType.{writeIntType}, {pathLiteral}{hopsArg}{extraPtrArgs});";
    } else if (ptrAttr.AccessChainToBaseMember is { } baseChain) {
      nonNullCall =
          $"{writerName}.WritePointerToMemberRelativeToMember(IntegerType.{writeIntType}, {pathLiteral}, {targetHops}, {CodegenFormatting.FormatStringLiteral(baseChain.Path)}, {baseChain.ParentScopeHops}{extraPtrArgs});";
    } else if (ptrAttr.BaseQueue is { } baseQueue) {
      nonNullCall =
          $"{writerName}.WritePointerToMemberRelativeToQueue(IntegerType.{writeIntType}, {pathLiteral}, {targetHops}, {CodegenFormatting.FormatStringLiteral(baseQueue)}{extraPtrArgs});";
    } else {
      nonNullCall =
          $"{writerName}.WritePointerToMemberRelativeToScope(IntegerType.{writeIntType}, {pathLiteral}{hopsArg}{extraPtrArgs});";
    }

    sw.EnterBlock($"for (var i = 0; i < {targetCountExpr}; ++i)");
    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignStart,
        writerName,
        target.SelfAccessor);
    if (ptrAttr.NullValue is { } nullValue) {
      var targetElemExpr = CodegenFormatting.FormatSequenceElementAccess(
          targetSeqExpr,
          ptrAttr.TargetSequenceType,
          "i");
      sw.EnterBlock($"if ({targetElemExpr} == null)");
      sw.WriteLine(
          $"{PrimitiveCodegen.GetNullWritePrimitiveText(writeIntType, nullValue, writerName)};");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine(nonNullCall);
      sw.ExitBlock();
    } else {
      sw.WriteLine(nonNullCall);
    }
    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignEnd,
        writerName,
        target.SelfAccessor);
    sw.ExitBlock();
  }

  private static void EmitWriteParallelCounts_(
      ISourceWriter sw,
      SequenceTarget target,
      IIntegerMemberType elemInt,
      string writerName) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var selfPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);
    var entries =
        new System.Collections.Generic.List<(string OuterLenExpr, string ElemValueExpr)>();

    foreach (var m in elemInt.LengthOfStringMembers) {
      var seqExpr =
          $"{selfPrefix}{CodegenFormatting.FormatEscapedMemberPath(m.Name)}";
      var elemExpr = CodegenFormatting.FormatSequenceElementAccess(
          seqExpr,
          m.ReferencedSequenceType,
          "i");
      var valExpr = m.SequenceElementIsNullable
          ? $"{elemExpr}?.Length ?? 0"
          : $"{elemExpr}.Length";
      entries.Add(($"{seqExpr}.{m.SequenceLengthName}", valExpr));
    }
    foreach (var m in elemInt.ByteLengthOfStringMembers) {
      var seqExpr =
          $"{selfPrefix}{CodegenFormatting.FormatEscapedMemberPath(m.Name)}";
      var elemExpr = CodegenFormatting.FormatSequenceElementAccess(
          seqExpr,
          m.ReferencedSequenceType,
          "i");
      string valExpr;
      if (m.StringEncoding == TextEncoding.Ascii) {
        valExpr = m.SequenceElementIsNullable
            ? $"{elemExpr}?.Length ?? 0"
            : $"{elemExpr}.Length";
      } else {
        var encodingExpr =
            $"TextEncoding.{m.StringEncoding}.GetEncoding({writerName}.Endianness)";
        valExpr = m.SequenceElementIsNullable
            ? $"({elemExpr} == null ? 0 : {encodingExpr}.GetByteCount({elemExpr}))"
            : $"{encodingExpr}.GetByteCount({elemExpr})";
      }
      entries.Add(($"{seqExpr}.{m.SequenceLengthName}", valExpr));
    }
    foreach (var m in elemInt.LengthOfSequenceMembers) {
      var seqExpr =
          $"{selfPrefix}{CodegenFormatting.FormatEscapedMemberPath(m.Name)}";
      var elemExpr = CodegenFormatting.FormatSequenceElementAccess(
          seqExpr,
          m.ReferencedSequenceType,
          "i");
      var innerLenName = m.InnerSequenceLengthName!;
      var valExpr = m.SequenceElementIsNullable
          ? $"{elemExpr}?.{innerLenName} ?? 0"
          : $"{elemExpr}.{innerLenName}";
      entries.Add(($"{seqExpr}.{m.SequenceLengthName}", valExpr));
    }
    foreach (var m in elemInt.ByteLengthOfSequenceMembers) {
      var seqExpr =
          $"{selfPrefix}{CodegenFormatting.FormatEscapedMemberPath(m.Name)}";
      var elemExpr = CodegenFormatting.FormatSequenceElementAccess(
          seqExpr,
          m.ReferencedSequenceType,
          "i");
      var innerLenName = m.InnerSequenceLengthName!;
      var lenExpr = m.SequenceElementIsNullable
          ? $"{elemExpr}?.{innerLenName} ?? 0"
          : $"{elemExpr}.{innerLenName}";
      var elemBytes = m.InnerFixedElementByteSize ?? 1;
      var valExpr = elemBytes <= 1 ? lenExpr : $"(({lenExpr}) * {elemBytes})";
      entries.Add(($"{seqExpr}.{m.SequenceLengthName}", valExpr));
    }

    if (sequenceMemberType.IsLengthConst) {
      sw.WriteLine(
          $"Asserts.Equal({sequenceMemberType.ConstLength}, {entries[0].OuterLenExpr});");
    }
    if (entries.Count > 1) {
      sw.WriteLine(
          $"Asserts.AllEqual({string.Join(", ", entries.Select(e => e.OuterLenExpr))});");
    }

    var useAltFormat = elemInt.UseAltFormat;
    var altFormat = elemInt.AltFormat;
    var primitiveType = elemInt.PrimitiveType;
    var writeType = useAltFormat ? altFormat.AsPrimitiveType() : primitiveType;

    sw.EnterBlock($"for (var i = 0; i < {entries[0].OuterLenExpr}; ++i)");
    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignStart,
        writerName,
        target.SelfAccessor);
    if (entries.Count > 1) {
      sw.WriteLine(
          $"Asserts.AllEqual({string.Join(", ", entries.Select(e => e.ElemValueExpr))});");
    }

    var countExpr = entries[0].ElemValueExpr;
    if ((useAltFormat || primitiveType != SchemaPrimitiveType.Enum) &&
        !writeType.AsIntegerType().CanAcceptAnInt32()) {
      sw.WriteLine(
          $"{PrimitiveCodegen.GetWritePrimitiveText(
              SchemaPrimitiveType.Int32,
              useAltFormat ? altFormat : primitiveType.AsNumberType(),
              countExpr,
              writerName)};");
    } else {
      sw.WriteLine(
          $"{PrimitiveCodegen.GetWritePrimitiveText(elemInt, countExpr, writerName, target.SelfAccessor)};");
    }
    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignEnd,
        writerName,
        target.SelfAccessor);
    sw.ExitBlock();
  }

  private static void WriteAllElements_(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    if (target.SequenceTypeInfo.IsStructOfArrays) {
      StructOfArraysCodegen.EmitWriteSoa(sw, target, writerName);
      return;
    }

    if (TryToWriteManyIntoArrayAtOnce_(sw, target, writerName)) {
      return;
    }

    var sequenceMemberType = target.SequenceTypeInfo;
    var elementType = target.ElementType;
    if (target.Kind == SequenceType.MULTI_DIM_ARRAY) {
      EmitMultiDimWriteLoops_(sw, target, writerName);
      return;
    }

    var idxVar = target.NestDepth == 0 ? "i" : $"_i{target.NestDepth}";
    var skipNullElem =
        elementType is { IsNullable: true } &&
        (target.TrackElementPositions ||
         target.Member.Offset is { OffsetMemberIsSequence: true });
    var writeTargetExpr = target.WriteEnumerableExpr;

    if (elementType is ISequenceMemberType innerSeq) {
      if (innerSeq.LengthSourceType is not (SequenceCountType.Unspecified
                                         or SequenceCountType.ReadOnly) ||
          target.TrackElementPositions ||
          skipNullElem) {
        sw.EnterBlock($"for (var {idxVar} = 0; {idxVar} < {target.LengthExpr}; ++{idxVar})");
        string rowExpr;
        if (skipNullElem) {
          EmitNullSkipCheck_(sw, elementType, $"{writeTargetExpr}[{idxVar}]", out rowExpr);
        } else {
          sw.WriteLine($"var _row = {writeTargetExpr}[{idxVar}];");
          rowExpr = "_row";
        }
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        if (target.TrackElementPositions) {
          sw.WriteLine($"{writerName}.MarkStartOfElement({idxVar});");
        }
        var innerMember = new SchemaValueMember(
            Name: $"{target.Member.Name}_Inner",
            MemberType: innerSeq,
            IsSkipped: false,
            AlignStart: null,
            AlignEnd: null,
            PadStart: null,
            PadEnd: null,
            If: null,
            Offset: null,
            ScopedSize: null,
            QueueName: null,
            IsPosition: false,
            CaptureReadPosition: false,
            IsShared: false,
            Endianness: null,
            Provides: default,
            ProvideRequiresNullCheck: false);
        SequenceCodegen.EmitWriteImmediateLength(
            sw,
            innerMember,
            innerSeq,
            writerName,
            selfAccessor: target.SelfAccessor,
            explicitTargetAccessor: rowExpr);
        EmitWriteArray(
            sw,
            new SequenceTarget(
                innerMember,
                targetAccessor: rowExpr,
                selfAccessor: target.SelfAccessor,
                elementIndexExpr: idxVar,
                nestDepth: target.NestDepth + 1),
            writerName);
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
        return;
      }

      sw.EnterBlock($"foreach (var _row in {writeTargetExpr})");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      if (innerSeq.SequenceType is SequenceType.MUTABLE_ARRAY
                                or SequenceType.MEMORY
                                or SequenceType.READ_ONLY_MEMORY &&
          SchemaGeneratorUtil.TryGetBulkSpanMethod(
              innerSeq.ElementType,
              out var innerPluralLabel,
              out var innerExtraArg,
              target.SelfAccessor)) {
        var rowTarget = SequenceTarget.GetRowSpanAccess(innerSeq, "_row");
        var commaExtra = innerExtraArg != null ? $", {innerExtraArg}" : "";
        sw.WriteLine(
            $"{writerName}.Write{innerPluralLabel}({rowTarget}{commaExtra});");
      } else {
        var rowSpanAccess = SequenceTarget.GetRowSpanAccess(innerSeq, "_row");
        sw.EnterBlock($"for (var _j = 0; _j < _row.{innerSeq.LengthName}; ++_j)");
        ElementCodegen.EmitWriteElementValue(
            sw,
            innerSeq.ElementType,
            writerName,
            $"{rowSpanAccess}[_j]",
            selfAccessor: target.SelfAccessor);
        sw.ExitBlock();
      }
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    if (elementType is IPrimitiveMemberType primitiveElementType) {
      if (primitiveElementType is IIntegerMemberType elemInt) {
        if (elemInt.PointerToAttribute is { } parallelPtrAttr) {
          EmitWriteParallelPointers_(
              sw,
              target,
              elemInt,
              parallelPtrAttr,
              writerName);
          return;
        }
        if (elemInt.LengthOfStringMembers.Count > 0 ||
            elemInt.ByteLengthOfStringMembers.Count > 0 ||
            elemInt.LengthOfSequenceMembers.Count > 0 ||
            elemInt.ByteLengthOfSequenceMembers.Count > 0) {
          EmitWriteParallelCounts_(sw, target, elemInt, writerName);
          return;
        }
      }

      sw.EnterBlock($"for (var {idxVar} = 0; {idxVar} < {target.LengthExpr}; ++{idxVar})");
      var primValExpr = $"{writeTargetExpr}[{idxVar}]";
      if (skipNullElem) {
        EmitNullSkipCheck_(sw, elementType, primValExpr, out primValExpr);
      }
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      if (target.TrackElementPositions) {
        sw.WriteLine($"{writerName}.MarkStartOfElement({idxVar});");
      }
      sw.WriteLine(
          $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(primitiveElementType, primValExpr, writerName, target.SelfAccessor)};");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    if (elementType is IKnownStructMemberType knownStructElementType) {
      if (target.TrackElementPositions || skipNullElem) {
        sw.EnterBlock($"for (var {idxVar} = 0; {idxVar} < {target.LengthExpr}; ++{idxVar})");
        var ksValExpr = $"{writeTargetExpr}[{idxVar}]";
        if (skipNullElem) {
          EmitNullSkipCheck_(sw, elementType, ksValExpr, out ksValExpr);
        }
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        if (target.TrackElementPositions) {
          sw.WriteLine($"{writerName}.MarkStartOfElement({idxVar});");
        }
        sw.WriteLine(
            $"{KnownStructCodegen.GetWriteKnownStructText(knownStructElementType, ksValExpr, writerName, target.SelfAccessor)};");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
        return;
      }

      sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      sw.WriteLine(
          $"{KnownStructCodegen.GetWriteKnownStructText(knownStructElementType, "e", writerName, target.SelfAccessor)};");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    if (elementType is IStringType stringElementType) {
      if (target.TrackElementPositions || skipNullElem || target.ElementIndexExpr != null) {
        sw.EnterBlock($"for (var {idxVar} = 0; {idxVar} < {target.LengthExpr}; ++{idxVar})");
        var strValExpr = $"{writeTargetExpr}[{idxVar}]";
        if (skipNullElem) {
          EmitNullSkipCheck_(sw, elementType, strValExpr, out strValExpr);
        }
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        if (target.TrackElementPositions) {
          sw.WriteLine($"{writerName}.MarkStartOfElement({idxVar});");
        }
        ElementCodegen.EmitWriteElementValue(
            sw,
            stringElementType,
            writerName,
            strValExpr,
            stringDefaultUnspecifiedAsRaw: false);
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
        return;
      }

      sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      ElementCodegen.EmitWriteElementValue(
          sw,
          stringElementType,
          writerName,
          "e",
          stringDefaultUnspecifiedAsRaw: false);
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    if (elementType is IContainerMemberType containerElementType) {
      var isStruct = containerElementType.IsStruct;
      var isIndexed = containerElementType.IsIndexed;
      var isChild = containerElementType.IsChild;
      var isMemory = target.IsSpanMemory;

      if (!isIndexed &&
          !(isStruct && isChild) &&
          !isMemory &&
          !target.TrackElementPositions &&
          !skipNullElem) {
        sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        if (isChild) {
          sw.WriteLine($"e.Parent = {target.SelfAccessor};");
        }
        sw.WriteLine($"e.Write({writerName});");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var {idxVar} = 0; {idxVar} < {target.LengthExpr}; ++{idxVar})");
        string contExpr;
        if (skipNullElem) {
          EmitNullSkipCheck_(sw, elementType, $"{writeTargetExpr}[{idxVar}]", out contExpr);
        } else {
          sw.WriteLine($"var e = {writeTargetExpr}[{idxVar}];");
          contExpr = "e";
        }
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        if (target.TrackElementPositions) {
          sw.WriteLine($"{writerName}.MarkStartOfElement({idxVar});");
        }
        ElementCodegen.EmitWriteElementValue(
            sw,
            containerElementType,
            writerName,
            contExpr,
            indexExpr: idxVar,
            selfAccessor: target.SelfAccessor);
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
      }
      return;
    }

    if (elementType is ITupleMemberType tupleElementType) {
      if (target.TrackElementPositions || skipNullElem) {
        sw.EnterBlock($"for (var {idxVar} = 0; {idxVar} < {target.LengthExpr}; ++{idxVar})");
        var tupleValExpr = $"{writeTargetExpr}[{idxVar}]";
        if (skipNullElem) {
          EmitNullSkipCheck_(sw, elementType, tupleValExpr, out tupleValExpr);
        }
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        if (target.TrackElementPositions) {
          sw.WriteLine($"{writerName}.MarkStartOfElement({idxVar});");
        }
        TupleCodegen.EmitWriteTupleValue(
            sw,
            tupleElementType,
            writerName,
            tupleValExpr,
            target.SelfAccessor);
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
        return;
      }

      sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      TupleCodegen.EmitWriteTupleValue(
          sw,
          tupleElementType,
          writerName,
          "e",
          target.SelfAccessor);
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    throw new NotImplementedException();
  }

  private static void EmitMultiDimWriteLoops_(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var rank = sequenceMemberType.ArrayRank;
    for (var d = 0; d < rank; ++d) {
      sw.EnterBlock($"for (var _d{d} = 0; _d{d} < {target.Target}.GetLength({d}); ++_d{d})");
    }

    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignStart,
        writerName,
        target.SelfAccessor);
    var indices = string.Join(", ", System.Linq.Enumerable.Range(0, rank).Select(d => $"_d{d}"));
    var elemExpr = $"{target.Target}[{indices}]";
    ElementCodegen.EmitWriteElementValue(
        sw,
        target.ElementType,
        writerName,
        elemExpr,
        stringDefaultUnspecifiedAsRaw: false,
        selfAccessor: target.SelfAccessor);
    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignEnd,
        writerName,
        target.SelfAccessor);

    for (var d = 0; d < rank; ++d) {
      sw.ExitBlock();
    }
  }

  private static bool TryToWriteManyIntoArrayAtOnce_(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    if (target.HasExplicitTarget ||
        target.TrackElementPositions ||
        target.SequenceTypeInfo.ElementAlignStart != null ||
        target.SequenceTypeInfo.ElementAlignEnd != null) {
      return false;
    }

    if (target.ElementType is IIntegerMemberType elemInt &&
        (elemInt.PointerToAttribute != null ||
         elemInt.LengthOfStringMembers.Count > 0 ||
         elemInt.ByteLengthOfStringMembers.Count > 0 ||
         elemInt.LengthOfSequenceMembers.Count > 0 ||
         elemInt.ByteLengthOfSequenceMembers.Count > 0)) {
      return false;
    }

    if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(
            target.SequenceTypeInfo,
            target.Member,
            out var spanText,
            forWrite: true,
            selfAccessor: target.SelfAccessor)) {
      return false;
    }

    if (!SchemaGeneratorUtil.TryGetBulkSpanMethod(
            target.ElementType!,
            out var pluralLabel,
            out var extraFormatArg,
            target.SelfAccessor)) {
      if (target.ElementType is IContainerMemberType {
              BulkStructKind: not parser.BulkStructKind.NONE,
              IsNullable: false,
              IsChild: false,
              IsIndexed: false,
          } bulkElement &&
          target.Kind is SequenceType.MUTABLE_ARRAY
                      or SequenceType.IMMUTABLE_ARRAY
                      or SequenceType.MUTABLE_LIST
                      or SequenceType.MEMORY
                      or SequenceType.READ_ONLY_MEMORY) {
        var spanArg = target.Kind == SequenceType.MUTABLE_ARRAY
            ? $"{spanText}.AsSpan()"
            : spanText;
        if (bulkElement.BulkStructKind == parser.BulkStructKind.MIXED_WIDTH) {
          var loopTarget = target.Kind is SequenceType.MEMORY or SequenceType.READ_ONLY_MEMORY
              ? spanArg
              : target.Target;
          sw.EnterBlock($"if (!{writerName}.IsOppositeEndiannessOfSystem)");
          sw.WriteLine($"{writerName}.WriteUnmanagedStructs({spanArg}, 1);");
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.EnterBlock($"foreach (var e in {loopTarget})");
          sw.WriteLine($"e.Write({writerName});");
          sw.ExitBlock();
          sw.ExitBlock();
          return true;
        }

        if (bulkElement.BulkFixedEndianness is { } fixedEndian) {
          sw.WriteLine(
              $"{writerName}.WriteFixedEndianUnmanagedStructs({spanArg}, {bulkElement.BulkComponentStride}, {SchemaGeneratorUtil.GetEndiannessName(fixedEndian)});");
        } else {
          sw.WriteLine(
              $"{writerName}.WriteUnmanagedStructs({spanArg}, {bulkElement.BulkComponentStride});");
        }
        return true;
      }

      return false;
    }

    var commaExtra = extraFormatArg != null ? $", {extraFormatArg}" : "";
    sw.WriteLine(
        $"{writerName}.Write{pluralLabel}({spanText}{commaExtra});");
    return true;
  }
}

