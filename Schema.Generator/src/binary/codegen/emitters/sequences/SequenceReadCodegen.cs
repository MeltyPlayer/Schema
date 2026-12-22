using System;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.codegen.emitters;

internal static class SequenceReadCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadArray(
      ISourceWriter sw,
      SequenceTarget target) {
    var arrayType = target.SequenceTypeInfo;
    target.EmitInitializeNullableIfNeeded(sw);

    if (arrayType.SwitchOnElements is { } switchOnElements) {
      UnionCodegen.EmitSwitchOnElementsReadSequence(
          sw,
          arrayType,
          target.Member,
          switchOnElements,
          target);
      return;
    }

    if (arrayType.LengthSourceType == SequenceCountType.UntilEndOfStream) {
      EmitReadUntilEof_(sw, target);
      return;
    }

    if (arrayType.PointersToElements is { } ptrsModel &&
        arrayType.LengthSourceType == SequenceCountType.UntilSentinel &&
        arrayType.Until is { } ptrUntil) {
      PointersToElementsCodegen.EmitReadUntilSentinel(
          sw,
          arrayType,
          target.Member,
          ptrsModel,
          ptrUntil,
          target);
      return;
    }

    if (arrayType.LengthSourceType == SequenceCountType.UntilSentinel &&
        arrayType.Until is { } until) {
      EmitReadUntilSentinel_(sw, target, until);
      return;
    }

    if (arrayType.NextOffset is { } nextOffset) {
      EmitReadNextOffset_(sw, target, nextOffset);
      return;
    }

    var elemByteSize = arrayType.IsByteLength &&
                       SizeUtil.TryGetSizeOfType(
                           arrayType.ElementType,
                           out var fixedElemBytes) &&
                       fixedElemBytes > 0
        ? fixedElemBytes
        : 1;

    var hasConstLength =
        arrayType.LengthSourceType == SequenceCountType.ConstLength;
    var effectiveConstLength = arrayType.IsByteLength && hasConstLength
        ? arrayType.ConstLength / (uint) elemByteSize
        : arrayType.ConstLength;
    if (hasConstLength && effectiveConstLength == 0) {
      target.EmitEmpty(sw);
      return;
    }

    var isImmediate =
        arrayType.LengthSourceType == SequenceCountType.ImmediateValue;
    var rawLengthName = arrayType.LengthSourceType switch {
        SequenceCountType.ImmediateValue => "c",
        SequenceCountType.OtherMember =>
            FormatOtherMemberSequenceLength_(arrayType.LengthMember!, target),
        SequenceCountType.ConstLength =>
            $"{effectiveConstLength}",
        SequenceCountType.ReadOnly =>
            $"{target.Target}.{arrayType.LengthName}",
    };
    var lengthExpr = arrayType.IsByteLength &&
                     !hasConstLength &&
                     arrayType.LengthSourceType != SequenceCountType.ReadOnly &&
                     elemByteSize > 1
        ? $"{rawLengthName} / {elemByteSize}"
        : rawLengthName;

    if (target.NeedsTempArrayOnFixedRead) {
      var castText = GetSequenceLengthCastText_(arrayType, isImmediate);

      sw.EnterBlock();
      if (isImmediate) {
        if (arrayType.LengthWidthChain is { } lengthWidthChain) {
          var widthExpr = target.FormatSelfPath(lengthWidthChain.RawPath);
          sw.WriteLine($"var {rawLengthName} = {READER_}.ReadUInt64({widthExpr});");
        } else {
          var readType = SchemaGeneratorUtil.GetIntLabel(
              arrayType.ImmediateLengthType);
          sw.WriteLine($"var {rawLengthName} = {READER_}.Read{readType}();");
        }
      }

      if (arrayType.IsByteLength &&
          arrayType.LengthSourceType != SequenceCountType.ConstLength &&
          elemByteSize > 1) {
        sw.WriteLine($"Asserts.True({rawLengthName} % {elemByteSize} == 0);");
      }

      var formattedLen = lengthExpr != rawLengthName && castText.Length > 0
          ? $"{castText}({lengthExpr})"
          : $"{castText}{lengthExpr}";
      var tempAllocExpr = SequenceCodegen.IsUnmanagedSequenceElement(arrayType)
          ? $"SequencesUtil.AllocateUninitializedArray<{arrayType.ElementQualifiedName}>({formattedLen})"
          : $"new {arrayType.ElementQualifiedName}[{formattedLen}]";
      sw.WriteLine($"var _arr = {tempAllocExpr};");
      ReadIntoTarget_(
          sw,
          new SequenceTarget(
              target.Member,
              targetAccessor: "_arr",
              arrayLengthExpr: "_arr.Length",
              selfAccessor: target.SelfAccessor));
      target.EmitCommitFromArray(sw, "_arr");
      sw.ExitBlock();
      return;
    }

    if (arrayType.LengthSourceType != SequenceCountType.ReadOnly) {
      var castText = GetSequenceLengthCastText_(arrayType, isImmediate);

      if (isImmediate) {
        sw.EnterBlock();
        if (arrayType.LengthWidthChain is { } lengthWidthChain) {
          var widthExpr = target.FormatSelfPath(lengthWidthChain.RawPath);
          sw.WriteLine($"var {rawLengthName} = {READER_}.ReadUInt64({widthExpr});");
        } else {
          var readType = SchemaGeneratorUtil.GetIntLabel(
              arrayType.ImmediateLengthType);
          sw.WriteLine($"var {rawLengthName} = {READER_}.Read{readType}();");
        }
      }

      if (arrayType.IsByteLength &&
          arrayType.LengthSourceType != SequenceCountType.ConstLength &&
          elemByteSize > 1) {
        sw.WriteLine($"Asserts.True({rawLengthName} % {elemByteSize} == 0);");
      }

      var formattedLen = lengthExpr != rawLengthName && castText.Length > 0
          ? $"{castText}({lengthExpr})"
          : $"{castText}{lengthExpr}";
      SequenceCodegen.EmitResizeArray(
          sw,
          target.Member,
          formattedLen,
          target.HasExplicitTarget || target.SelfAccessor != "this"
              ? target.Target
              : null);

      if (target.Member.CaptureReadPosition && !target.HasExplicitTarget) {
        sw.WriteLine($"_pos_{target.Member.Name.TrimStart('@')} = {READER_}.Position;");
      }

      if (isImmediate) {
        sw.ExitBlock();
      }
    }

    ReadIntoTarget_(sw, target);
  }

  private static string FormatOtherMemberSequenceLength_(
      IMemberReference lengthMember,
      SequenceTarget target) {
    var pathExpr = target.FormatSelfPath(lengthMember.Name);
    if (!lengthMember.IsSequence) {
      return pathExpr;
    }

    if (target.ElementIndexExpr is { } elemIdx) {
      return CodegenFormatting.FormatSequenceElementAccess(
          pathExpr,
          lengthMember.ReferencedSequenceType,
          elemIdx);
    }

    return $"{pathExpr}.{lengthMember.SequenceLengthName}";
  }

  private static string GetSequenceLengthCastText_(
      ISequenceMemberType arrayType,
      bool isImmediate) {
    if ((isImmediate &&
         (arrayType.LengthWidthChain != null ||
          !arrayType.ImmediateLengthType.CanBeStoredInAnInt32())) ||
        (arrayType.LengthSourceType == SequenceCountType.OtherMember &&
         arrayType.LengthMember is { IsSequence: true } seqLenMember &&
         !seqLenMember.SequenceElementPrimitiveType
                      .AsIntegerType()
                      .CanBeStoredInAnInt32() &&
         targetHasElemIndex_(arrayType, seqLenMember)) ||
        (arrayType.LengthSourceType == SequenceCountType.OtherMember &&
         arrayType.LengthMember is { IsSequence: false } scalarLenMember &&
         !scalarLenMember.PrimitiveType
                         .AsIntegerType()
                         .CanBeStoredInAnInt32())) {
      return "(int) ";
    }
    return "";

    static bool targetHasElemIndex_(
        ISequenceMemberType _,
        IMemberReference seqMem)
      => seqMem.SequenceElementIsInteger;
  }

  private static void EmitReadUntilEof_(
      ISourceWriter sw,
      SequenceTarget target) {
    var arrayType = target.SequenceTypeInfo;
    var sequenceType = target.Kind;
    var qualifiedElementName = arrayType.ElementQualifiedName;
    var memberAccessor = target.Target;

    var isMutableArray = sequenceType == SequenceType.MUTABLE_ARRAY;
    var isImmutableArray = sequenceType == SequenceType.IMMUTABLE_ARRAY;
    var isMemory = target.IsSpanMemory;
    var isArray = isMutableArray || isImmutableArray || isMemory;

    if (arrayType.IsStructOfArrays) {
      SizeUtil.TryGetSizeOfType(arrayType.ElementType, out var soaElemSize);
      sw.EnterBlock();
      sw.WriteLine(
          $"Asserts.True(SequencesUtil.TryGetRemainingElementCount({READER_}, {soaElemSize}, out var _soaCount));");
      if (soaElemSize > 1) {
        sw.WriteLine(
            $"Asserts.True(({READER_}.Length - {READER_}.Position) % {soaElemSize} == 0);");
      }
      if (isMutableArray || sequenceType == SequenceType.MEMORY) {
        SequenceCodegen.EmitResizeArray(
            sw,
            target.Member,
            "_soaCount",
            target.HasExplicitTarget || target.SelfAccessor != "this"
                ? target.Target
                : null);
      }
      StructOfArraysCodegen.EmitReadSoa(sw, target, "_soaCount", isUntilEof: true);
      sw.ExitBlock();
      return;
    }

    if (isArray &&
        arrayType.ElementAlignStart == null &&
        arrayType.ElementAlignEnd == null &&
        SizeUtil.TryGetSizeOfType(arrayType.ElementType, out var size)) {
      var remainingLengthAccessor = $"{READER_}.Length - {READER_}.Position";
      var sizeLog2 = Math.Log(size, 2);

      string readCountAccessor;
      if (size == 1) {
        readCountAccessor = remainingLengthAccessor;
      } else if (sizeLog2 % 1 == 0) {
        readCountAccessor = $"({remainingLengthAccessor}) >> {sizeLog2}";
      } else {
        readCountAccessor = $"({remainingLengthAccessor}) / {size}";
      }

      if (SchemaGeneratorUtil.TryGetBulkSpanMethod(
              target.ElementType!,
              out var pluralLabel,
              out var extraFormatArg,
              target.SelfAccessor)) {
        var commaExtra = extraFormatArg != null ? $", {extraFormatArg}" : "";
        if (isImmutableArray) {
          sw.WriteLine(
              $"{memberAccessor} = SequencesUtil.MoveToImmutableArray({READER_}.Read{pluralLabel}({readCountAccessor}{commaExtra}));");
        } else {
          sw.WriteLine(
              $"{memberAccessor} = {READER_}.Read{pluralLabel}({readCountAccessor}{commaExtra});");
        }
      } else if (target.ElementType is IContainerMemberType {
                     BulkStructKind: parser.BulkStructKind.BYTE_ONLY or parser.BulkStructKind.UNIFORM_WIDTH,
                     BulkFixedEndianness: null,
                     IsNullable: false,
                     IsChild: false,
                     IsIndexed: false,
                 } bulkUntil &&
                 !target.ElementType.IsReadOnly &&
                 (isMutableArray || isImmutableArray)) {
        var callText =
            $"{READER_}.ReadUnmanagedStructsUntilEof<{qualifiedElementName}>({bulkUntil.BulkComponentStride})";
        if (isImmutableArray) {
          sw.WriteLine(
              $"{memberAccessor} = SequencesUtil.MoveToImmutableArray({callText});");
        } else {
          sw.WriteLine($"{memberAccessor} = {callText};");
        }
      } else {
        var useTempArr = isImmutableArray || isMemory;
        var tempArrTarget = useTempArr ? "_arr" : memberAccessor;
        if (useTempArr) {
          sw.EnterBlock();
          sw.WriteLine(
              $"var _arr = new {qualifiedElementName}[{readCountAccessor}];");
        } else {
          sw.WriteLine(
              $"{memberAccessor} = new {qualifiedElementName}[{readCountAccessor}];");
        }

        sw.EnterBlock($"for (var i = 0; i < {tempArrTarget}.Length; ++i)");
        ElementCodegen.EmitReadAssignedElement(
            sw,
            target.ElementType,
            arrayType.ElementNonNullableQualifiedName,
            $"{tempArrTarget}[i] = ",
            ";",
            indexExpr: "i",
            targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor));
        sw.ExitBlock();

        if (useTempArr) {
          target.EmitCommitFromArray(sw, "_arr");
          sw.ExitBlock();
        }
      }

      return;
    }

    if ((isArray || sequenceType == SequenceType.MUTABLE_LIST) &&
        arrayType.ElementAlignStart == null &&
        arrayType.ElementAlignEnd == null &&
        SchemaGeneratorUtil.TryGetDynamicFormatBulkMethod(
            target.ElementType,
            target.SelfAccessor,
            out var dynPluralLabel,
            out var dynFormatArg)) {
      if (isImmutableArray) {
        sw.WriteLine(
            $"{memberAccessor} = SequencesUtil.MoveToImmutableArray({READER_}.Read{dynPluralLabel}UntilEof({dynFormatArg}));");
      } else if (sequenceType == SequenceType.MUTABLE_LIST) {
        sw.WriteLine(
            $"SequencesUtil.SetListFromArray({memberAccessor}, {READER_}.Read{dynPluralLabel}UntilEof({dynFormatArg}));");
      } else {
        sw.WriteLine(
            $"{memberAccessor} = {READER_}.Read{dynPluralLabel}UntilEof({dynFormatArg});");
      }
      return;
    }

    var fixedElemSize = 0;
    var hasFixedElemSize =
        arrayType.ElementAlignStart == null &&
        arrayType.ElementAlignEnd == null &&
        SizeUtil.TryGetSizeOfType(arrayType.ElementType, out fixedElemSize) &&
        fixedElemSize > 0;

    var isIndexed = target.ElementType is IContainerMemberType { IsIndexed: true };
    if (hasFixedElemSize && sequenceType == SequenceType.MUTABLE_LIST) {
      sw.EnterBlock();
      sw.WriteLine(
          $"var _hasExact = SequencesUtil.TryGetRemainingElementCount({READER_}, {fixedElemSize}, out var _count);");
      sw.WriteLine($"SequencesUtil.PrepareListForRead({memberAccessor}, _count);");
      sw.EnterBlock("if (_hasExact)");
      sw.EnterBlock("for (var _k = 0; _k < _count; ++_k)");
      ElementCodegen.EmitReadAssignedElement(
          sw,
          target.ElementType,
          arrayType.ElementNonNullableQualifiedName,
          $"{memberAccessor}.Add(",
          ");",
          indexExpr: isIndexed ? "_k" : null,
          targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor));
      sw.ExitBlock();
      sw.ExitBlock();
      sw.EnterBlock("else");
      if (isIndexed) {
        sw.WriteLine("var i = 0;");
      }
      sw.EnterBlock($"while (!{READER_}.Eof)");
      ElementCodegen.EmitReadAssignedElement(
          sw,
          target.ElementType,
          arrayType.ElementNonNullableQualifiedName,
          $"{memberAccessor}.Add(",
          ");",
          indexExpr: isIndexed ? "i++" : null,
          targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor));
      sw.ExitBlock();
      sw.ExitBlock();
      sw.ExitBlock();
      return;
    }

    sw.EnterBlock();
    if (hasFixedElemSize) {
      sw.WriteLine(
          $"var _cap = SequencesUtil.EstimateRemainingElementCount({READER_}, {fixedElemSize});");
    }

    var capArg = hasFixedElemSize ? "_cap" : "";
    if (!isArray) {
      sw.WriteLine($"{memberAccessor}.Clear();");
    }

    var listTarget = isArray ? "temp" : memberAccessor;
    if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine(
          $"var {listTarget} = System.Collections.Immutable.ImmutableArray.CreateBuilder<{qualifiedElementName}>({capArg});");
    } else if (isArray) {
      sw.WriteLine($"var {listTarget} = new List<{qualifiedElementName}>({capArg});");
    }

    if (isIndexed) {
      sw.WriteLine("var i = 0;");
    }

    sw.EnterBlock($"while (!{READER_}.Eof)");
    if (arrayType.ElementAlignStart != null) {
      SequenceCodegen.EmitElementAlign(
          sw,
          arrayType.ElementAlignStart,
          READER_,
          target.SelfAccessor);
      sw.EnterBlock($"if ({READER_}.Eof)");
      sw.WriteLine("break;");
      sw.ExitBlock();
    }
    ElementCodegen.EmitReadAssignedElement(
        sw,
        target.ElementType,
        arrayType.ElementNonNullableQualifiedName,
        $"{listTarget}.Add(",
        ");",
        indexExpr: isIndexed ? "i++" : null,
        targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor));
    SequenceCodegen.EmitElementAlign(
        sw,
        arrayType.ElementAlignEnd,
        READER_,
        target.SelfAccessor,
        guardNotEof: true);
    sw.ExitBlock();

    if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine($"{memberAccessor} = SequencesUtil.DrainToImmutable({listTarget});");
    } else {
      target.EmitCommitFromList(sw, listTarget);
    }
    sw.ExitBlock();
  }

  private static void EmitReadUntilSentinel_(
      ISourceWriter sw,
      SequenceTarget target,
      UntilModel until) {
    var arrayType = target.SequenceTypeInfo;
    var sequenceType = target.Kind;
    var qualifiedElementName = arrayType.ElementQualifiedName;
    var memberAccessor = target.Target;
    var isArray =
        sequenceType is SequenceType.MUTABLE_ARRAY
                        or SequenceType.MEMORY
                        or SequenceType.READ_ONLY_MEMORY
                        or SequenceType.IMMUTABLE_ARRAY;

    sw.EnterBlock();
    if (!isArray) {
      sw.WriteLine($"{memberAccessor}.Clear();");
    }

    var listTarget = isArray ? "temp" : memberAccessor;
    if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine(
          $"var {listTarget} = System.Collections.Immutable.ImmutableArray.CreateBuilder<{qualifiedElementName}>();");
    } else if (isArray) {
      sw.WriteLine($"var {listTarget} = new List<{qualifiedElementName}>();");
    }

    var isIndexed = target.ElementType is IContainerMemberType { IsIndexed: true };
    if (isIndexed) {
      sw.WriteLine("var i = 0;");
    }

    sw.EnterBlock("while (true)");
    SequenceCodegen.EmitElementAlign(
        sw,
        arrayType.ElementAlignStart,
        READER_,
        target.SelfAccessor);
    var targetPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);
    if (until.FirstMemberOnly && until.FirstMemberType is { } firstMemberType) {
      sw.WriteLine($"var _elemStart = {READER_}.Position;");
      if (until.FirstMemberEndianness is { } firstEnd) {
        sw.WriteLine($"{READER_}.PushMemberEndianness(Endianness.{firstEnd});");
      }
      if (ElementCodegen.TryEmitReadScalarExpr(
              sw,
              firstMemberType,
              out var firstReadExpr,
              targetPrefix)) {
        sw.WriteLine($"var _first = {firstReadExpr};");
      }
      if (until.FirstMemberEndianness != null) {
        sw.WriteLine($"{READER_}.PopEndianness();");
      }
      var firstCondExpr = CodegenFormatting.FormatUntilCondition(until, "_first");
      sw.EnterBlock($"if ({firstCondExpr})");
      sw.WriteLine("break;");
      sw.ExitBlock();
      sw.WriteLine($"{READER_}.Position = _elemStart;");
    }

    ElementCodegen.EmitReadElementToLocal(
        sw,
        target.ElementType,
        arrayType.ElementNonNullableQualifiedName,
        "e",
        indexExpr: isIndexed ? "i++" : null,
        targetPrefix: targetPrefix);
    SequenceCodegen.EmitElementAlign(
        sw,
        arrayType.ElementAlignEnd,
        READER_,
        target.SelfAccessor,
        guardNotEof: true);

    if (until.FirstMemberOnly) {
      sw.WriteLine($"{listTarget}.Add(e);");
    } else {
      var condExpr = CodegenFormatting.FormatUntilCondition(until, "e");
      if (until.IncludeTerminator) {
        sw.WriteLine($"{listTarget}.Add(e);");
        sw.EnterBlock($"if ({condExpr})");
        sw.WriteLine("break;");
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"if ({condExpr})");
        sw.WriteLine("break;");
        sw.ExitBlock();
        sw.WriteLine($"{listTarget}.Add(e);");
      }
    }
    sw.ExitBlock();

    if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine($"{memberAccessor} = SequencesUtil.DrainToImmutable({listTarget});");
    } else {
      target.EmitCommitFromList(sw, listTarget);
    }
    sw.ExitBlock();
  }

  private static void EmitReadNextOffset_(
      ISourceWriter sw,
      SequenceTarget target,
      NextOffsetModel nextOffset) {
    var arrayType = target.SequenceTypeInfo;
    var sequenceType = target.Kind;
    var qualifiedElementName = arrayType.ElementQualifiedName;
    var memberAccessor = target.Target;
    var isArray =
        sequenceType is SequenceType.MUTABLE_ARRAY
                        or SequenceType.MEMORY
                        or SequenceType.READ_ONLY_MEMORY
                        or SequenceType.IMMUTABLE_ARRAY;

    if (arrayType.LengthSourceType == SequenceCountType.ConstLength &&
        arrayType.ConstLength == 0) {
      target.EmitEmpty(sw);
      return;
    }

    sw.EnterBlock();

    var hasMaxCount = false;
    var isMaxCountUInt64 = false;
    var isMaxCountConst = false;
    switch (arrayType.LengthSourceType) {
      case SequenceCountType.ConstLength:
        hasMaxCount = true;
        isMaxCountConst = true;
        break;
      case SequenceCountType.ImmediateValue:
        hasMaxCount = true;
        if (arrayType.LengthWidthChain is { } lengthWidthChain) {
          var widthExpr = target.FormatSelfPath(lengthWidthChain.RawPath);
          sw.WriteLine($"var _maxCount = {READER_}.ReadUInt64({widthExpr});");
          isMaxCountUInt64 = true;
        } else {
          var readType = SchemaGeneratorUtil.GetIntLabel(arrayType.ImmediateLengthType);
          sw.WriteLine($"var _maxCount = {READER_}.Read{readType}();");
          isMaxCountUInt64 = arrayType.ImmediateLengthType == IntegerType.UInt64;
        }
        if (target.Member.CaptureReadPosition && !target.HasExplicitTarget) {
          sw.WriteLine($"_pos_{target.Member.Name.TrimStart('@')} = {READER_}.Position;");
        }
        break;
      case SequenceCountType.OtherMember:
        hasMaxCount = true;
        var rawLenExpr = FormatOtherMemberSequenceLength_(arrayType.LengthMember!, target);
        isMaxCountUInt64 = arrayType.LengthMember is { } lenMember &&
                           (lenMember.IsSequence
                               ? lenMember.SequenceElementPrimitiveType == SchemaPrimitiveType.UInt64
                               : lenMember.PrimitiveType == SchemaPrimitiveType.UInt64);
        if (isMaxCountUInt64) {
          sw.WriteLine($"var _maxCount = {rawLenExpr};");
        } else {
          sw.WriteLine($"var _maxCount = (long) ({rawLenExpr});");
        }
        break;
    }

    if (!isArray) {
      sw.WriteLine($"{memberAccessor}.Clear();");
    }

    var listTarget = isArray ? "temp" : memberAccessor;
    if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine(
          $"var {listTarget} = System.Collections.Immutable.ImmutableArray.CreateBuilder<{qualifiedElementName}>();");
    } else if (isArray) {
      sw.WriteLine($"var {listTarget} = new System.Collections.Generic.List<{qualifiedElementName}>();");
    }

    var maxReachedCond = isMaxCountConst
        ? $"(uint) _nodeIdx >= {arrayType.ConstLength}u"
        : isMaxCountUInt64
            ? "(ulong) _nodeIdx >= _maxCount"
            : "_nodeIdx >= _maxCount";

    if (hasMaxCount && !isMaxCountUInt64 && !isMaxCountConst) {
      sw.WriteLine("Asserts.True(_maxCount >= 0);");
    }

    var restoreNode0Cursor = target.Member.Offset == null;
    if (restoreNode0Cursor) {
      sw.WriteLine("long _afterNode0Pos = -1;");
    }

    sw.WriteLine("var _visitedPositions = new System.Collections.Generic.HashSet<long>();");
    sw.WriteLine("var _nodeIdx = 0;");

    var isIndexed = target.ElementType is IContainerMemberType { IsIndexed: true };
    var nullValueExpr = CodegenFormatting.FormatNullSentinelLiteral(
        nextOffset.NextOffsetIntegerType,
        nextOffset.NullValue);
    var explicitBaseExpr = nextOffset.BaseChain is { } baseChain
        ? new MemberAccessContext(target.SelfAccessor).FormatMember(baseChain.RawPath)
        : null;
    var targetPosExpr = CodegenFormatting.FormatPointerTargetPositionExpr(
        "_nextPtr",
        nextOffset.NextOffsetIntegerType,
        nextOffset.BytesPerUnit,
        nextOffset.AddressMask,
        nextOffset.PointerOrigin != 0 ? $"{nextOffset.PointerOrigin}L" : null,
        nextOffset.OffsetBias,
        nextOffset.FromEnd,
        nextOffset.SelfRelative,
        "_nodeStartPos",
        explicitBaseExpr,
        READER_,
        wrapAdditionInParens: false);

    sw.EnterBlock("while (true)");
    if (hasMaxCount) {
      sw.EnterBlock($"if ({maxReachedCond})");
      sw.WriteLine("break;");
      sw.ExitBlock();
    }

    sw.EnterBlock($"if (!_visitedPositions.Add({READER_}.GetAbsolutePosition()))");
    sw.WriteLine("throw new System.IO.InvalidDataException(\"Cycle detected while reading [RNextOffset] sequence.\");");
    sw.ExitBlock();

    if (nextOffset.SelfRelative) {
      sw.WriteLine($"var _nodeStartPos = {READER_}.Position;");
    }

    ElementCodegen.EmitReadElementToLocal(
        sw,
        target.ElementType,
        arrayType.ElementNonNullableQualifiedName,
        "e",
        indexExpr: isIndexed ? "_nodeIdx" : null,
        targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor));
    sw.WriteLine("++_nodeIdx;");
    sw.WriteLine($"{listTarget}.Add(e);");

    if (restoreNode0Cursor) {
      sw.EnterBlock("if (_afterNode0Pos < 0)");
      sw.WriteLine($"_afterNode0Pos = {READER_}.Position;");
      sw.ExitBlock();
    }

    sw.WriteLine($"var _nextPtr = e.{nextOffset.NextOffsetAccessorName};");
    sw.EnterBlock($"if (_nextPtr == {nullValueExpr})");
    sw.WriteLine("break;");
    sw.ExitBlock();

    if (hasMaxCount) {
      sw.EnterBlock($"if ({maxReachedCond})");
      sw.WriteLine("break;");
      sw.ExitBlock();
    }

    sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
    sw.ExitBlock();

    if (restoreNode0Cursor) {
      sw.EnterBlock("if (_afterNode0Pos >= 0)");
      sw.WriteLine($"{READER_}.Position = _afterNode0Pos;");
      sw.ExitBlock();
    }

    if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine($"{memberAccessor} = SequencesUtil.DrainToImmutable({listTarget});");
    } else {
      target.EmitCommitFromList(sw, listTarget);
    }
    sw.ExitBlock();
  }

  private static void ReadIntoTarget_(
      ISourceWriter sw,
      SequenceTarget target) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var sequenceType = target.Kind;
    var elementType = target.ElementType;

    if (sequenceType.IsISequence()) {
      sw.WriteLine($"{target.Target}.Read({READER_});");
      return;
    }

    if (sequenceMemberType.PointersToElements is { } pointersToElements) {
      PointersToElementsCodegen.EmitReadArray(
          sw,
          sequenceMemberType,
          target.Member,
          pointersToElements,
          target);
      return;
    }

    if (target.Member.Offset is { OffsetMemberIsSequence: true } parallelPtrOffset) {
      EmitReadParallelPointerSequence_(
          sw,
          sequenceMemberType,
          parallelPtrOffset,
          target);
      return;
    }

    if (sequenceMemberType.ScopedToNextOffset is { } sliceModel) {
      EmitReadScopedToNextOffset_(sw, sequenceMemberType, sliceModel, target);
      return;
    }

    if (sequenceMemberType.IsStructOfArrays) {
      StructOfArraysCodegen.EmitReadSoa(sw, target, target.LengthExpr);
      return;
    }

    if ((sequenceType is SequenceType.IMMUTABLE_ARRAY
                      or SequenceType.READ_ONLY_MEMORY) &&
        !target.HasExplicitTarget) {
      var roTargetPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);
      var loopExpr = sequenceType == SequenceType.READ_ONLY_MEMORY
          ? $"{target.Target}.Span"
          : target.Target;
      if (elementType is IPrimitiveMemberType readonlyPrimType) {
        sw.EnterBlock($"foreach (var e in {loopExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        sw.WriteLine($"{PrimitiveCodegen.GetAssertOneViaMethodText(readonlyPrimType, "e", roTargetPrefix)};");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else if (elementType is IKnownStructMemberType readonlyKnownStructType) {
        if (readonlyKnownStructType.IsColumnMajor) {
          throw new NotSupportedException(
              "Read-only [ColumnMajor] known struct sequence assertions are not supported.");
        }
        sw.EnterBlock($"foreach (var e in {loopExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        sw.WriteLine($"{PrimitiveCodegen.GetAssertOneViaMethodText(readonlyKnownStructType, "e", roTargetPrefix)};");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else if (elementType is IStringType readonlyStringType) {
        sw.EnterBlock($"foreach (var e in {loopExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        StringCodegen.EmitAssertStringValue(sw, readonlyStringType, "e");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else if (elementType is IContainerMemberType readonlyContainerType) {
        sw.EnterBlock($"foreach (var e in {loopExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        ElementCodegen.EmitReadExistingContainer(
            sw,
            readonlyContainerType,
            "e",
            indexExpr: null);
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else if (elementType is ITupleMemberType readonlyTupleType) {
        var counter = 0;
        sw.EnterBlock($"foreach (var e in {loopExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        var tupleExpr = TupleCodegen.EmitReadTupleExpression(
            sw,
            readonlyTupleType,
            target.SelfAccessor,
            ref counter);
        var expectedExpr = readonlyTupleType.IsNullable
            ? $"({readonlyTupleType.NonNullableQualifiedName}?) {tupleExpr}"
            : tupleExpr;
        sw.WriteLine($"Asserts.Equal(e, {expectedExpr});");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else {
        throw new NotImplementedException();
      }
      return;
    }

    if (sequenceType == SequenceType.MULTI_DIM_ARRAY) {
      EmitMultiDimReadLoops_(sw, target);
      return;
    }

    if (elementType is ISequenceMemberType innerSeq) {
      if (innerSeq.LengthSourceType is SequenceCountType.Unspecified
                                    or SequenceCountType.ReadOnly) {
        sw.EnterBlock($"foreach (var _row in {target.Target})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        if (innerSeq.SequenceType is SequenceType.MUTABLE_ARRAY
                                  or SequenceType.MEMORY &&
            SchemaGeneratorUtil.TryGetBulkSpanMethod(
                innerSeq.ElementType,
                out var innerPluralLabel,
                out var innerExtraArg,
                target.SelfAccessor)) {
          var rowTarget = SequenceTarget.GetRowSpanAccess(innerSeq, "_row");
          var commaExtra = innerExtraArg != null ? $", {innerExtraArg}" : "";
          sw.WriteLine(
              $"{READER_}.Read{innerPluralLabel}({rowTarget}{commaExtra});");
        } else {
          var rowSpanAccess = SequenceTarget.GetRowSpanAccess(innerSeq, "_row");
          sw.EnterBlock($"for (var _j = 0; _j < _row.{innerSeq.LengthName}; ++_j)");
          ElementCodegen.EmitReadAssignedElement(
              sw,
              innerSeq.ElementType,
              innerSeq.ElementNonNullableQualifiedName,
              $"{rowSpanAccess}[_j] = ",
              ";",
              targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor));
          sw.ExitBlock();
        }
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var _rowIdx = 0; _rowIdx < {target.LengthExpr}; ++_rowIdx)");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        ElementCodegen.EmitReadAssignedElement(
            sw,
            innerSeq,
            sequenceMemberType.ElementNonNullableQualifiedName,
            $"{target.ReadIndexTarget}[_rowIdx] = ",
            ";",
            targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor),
            elementIndexExpr: "_rowIdx");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      }
      return;
    }

    if (TryToReadManyIntoArrayViaMethod_(sw, target)) {
      return;
    }

    var targetPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);
    var targetSpanExpr = target.ReadIndexTarget;
    if (elementType is IPrimitiveMemberType primitiveElementType) {
      if (!primitiveElementType.IsReadOnly || target.HasExplicitTarget) {
        sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        sw.WriteLine(
            $"{targetSpanExpr}[i] = {PrimitiveCodegen.GetReadOneViaMethodText(primitiveElementType, targetPrefix)};");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        sw.WriteLine(
            $"{PrimitiveCodegen.GetAssertOneViaMethodText(primitiveElementType, "e", targetPrefix)};");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      }
      return;
    }

    if (elementType is IKnownStructMemberType knownStructElemType) {
      if (knownStructElemType.IsReadOnly && !target.HasExplicitTarget) {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        sw.WriteLine($"Asserts.Equal(e, {PrimitiveCodegen.GetReadOneViaMethodText(knownStructElemType, targetPrefix)});");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        sw.WriteLine(
            $"{targetSpanExpr}[i] = {PrimitiveCodegen.GetReadOneViaMethodText(knownStructElemType, targetPrefix)};");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      }
      return;
    }

    if (elementType is IStringType stringElementType) {
      if (stringElementType.IsReadOnly &&
          !target.HasExplicitTarget &&
          sequenceMemberType.LengthSourceType == SequenceCountType.ReadOnly) {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        StringCodegen.EmitAssertStringValue(sw, stringElementType, "e");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        ElementCodegen.EmitReadAssignedElement(
            sw,
            stringElementType,
            sequenceMemberType.ElementNonNullableQualifiedName,
            $"{targetSpanExpr}[i] = ",
            ";",
            targetPrefix: targetPrefix,
            elementIndexExpr: "i");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      }
      return;
    }

    if (elementType is IContainerMemberType containerElementType) {
      var isStruct = containerElementType.IsStruct;
      var isIndexed = containerElementType.IsIndexed;
      var elemTypeName = sequenceMemberType.ElementNonNullableQualifiedName;
      var hasDiCtor = containerElementType.DiConstructor is {
                          HasDiConstructor: true,
                          IsValid: true
                      };
      var requiresDiConstruction =
          (!containerElementType.ImplementsInstanceRead && containerElementType.HasStaticReadNew) ||
          hasDiCtor;
      if (requiresDiConstruction &&
          !isIndexed &&
          !containerElementType.IsChild &&
          containerElementType.HasStaticReadNew) {
        sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        sw.WriteLine($"{targetSpanExpr}[i] = {elemTypeName}.ReadNew({READER_});");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
        return;
      }
      var needsNullInit =
          !isStruct &&
          sequenceMemberType.LengthSourceType != SequenceCountType.ReadOnly &&
          (sequenceType is SequenceType.MUTABLE_ARRAY
                           or SequenceType.MEMORY ||
           target.HasExplicitTarget);

      if (!isStruct && !isIndexed && !needsNullInit && !requiresDiConstruction && sequenceType != SequenceType.MEMORY) {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        ElementCodegen.EmitReadExistingContainer(
            sw,
            containerElementType,
            "e",
            indexExpr: null,
            selfAccessor: target.SelfAccessor);
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        if ((target.HasExplicitTarget || requiresDiConstruction) && !isStruct) {
          ElementCodegen.EmitReadNewContainer(
              sw,
              containerElementType,
              elemTypeName,
              "e",
              isIndexed ? "i" : null,
              selfAccessor: target.SelfAccessor);
          sw.WriteLine($"{targetSpanExpr}[i] = e;");
        } else if (isStruct && !requiresDiConstruction && target.CanRefIndexElement) {
          sw.WriteLine($"ref var e = ref {targetSpanExpr}[i];");
          ElementCodegen.EmitReadExistingContainer(
              sw,
              containerElementType,
              "e",
              isIndexed ? "i" : null,
              selfAccessor: target.SelfAccessor);
        } else if (isStruct && hasDiCtor) {
          ElementCodegen.EmitReadNewContainer(
              sw,
              containerElementType,
              elemTypeName,
              "e",
              isIndexed ? "i" : null,
              selfAccessor: target.SelfAccessor);
          sw.WriteLine($"{targetSpanExpr}[i] = e;");
        } else {
          if (needsNullInit) {
            sw.WriteLine(
                $"var e = {targetSpanExpr}[i] ??= new {elemTypeName}();");
          } else {
            sw.WriteLine($"var e = {targetSpanExpr}[i];");
          }
          ElementCodegen.EmitReadExistingContainer(
              sw,
              containerElementType,
              "e",
              isIndexed ? "i" : null,
              selfAccessor: target.SelfAccessor);
          if (isStruct) {
            sw.WriteLine($"{targetSpanExpr}[i] = e;");
          }
        }
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      }

      return;
    }

    if (elementType is ITupleMemberType tupleElemType) {
      if (tupleElemType.IsReadOnly &&
          !target.HasExplicitTarget &&
          sequenceMemberType.LengthSourceType == SequenceCountType.ReadOnly) {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        var counter = 0;
        var tupleExpr = TupleCodegen.EmitReadTupleExpression(
            sw,
            tupleElemType,
            target.SelfAccessor,
            ref counter);
        sw.WriteLine($"Asserts.Equal(e, {tupleExpr});");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
        TupleCodegen.EmitReadAssignedTuple(
            sw,
            tupleElemType,
            $"{targetSpanExpr}[i] = ",
            ";",
            target.SelfAccessor);
        SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);
        sw.ExitBlock();
      }

      return;
    }

    throw new NotImplementedException();
  }

  private static bool TryToReadManyIntoArrayViaMethod_(
      ISourceWriter sw,
      SequenceTarget target) {
    if (target.SequenceTypeInfo.ElementAlignStart != null ||
        target.SequenceTypeInfo.ElementAlignEnd != null) {
      return false;
    }
    string spanText;
    if (target.HasExplicitTarget) {
      if (target.Kind == SequenceType.MUTABLE_LIST) {
        spanText = $"{target.Target}.AsSpan()";
      } else if (target.Kind == SequenceType.MEMORY) {
        spanText = $"{target.Target}.Span";
      } else if (target.Kind == SequenceType.MUTABLE_ARRAY) {
        spanText = target.Target;
      } else {
        return false;
      }
    } else if (target.SelfAccessor is "_m_" or "_soa_") {
      if (target.Kind is not (SequenceType.MUTABLE_ARRAY or SequenceType.MEMORY)) {
        return false;
      }
      spanText = target.ReadIndexTarget;
    } else if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(
                   target.SequenceTypeInfo,
                   target.Member,
                   out spanText,
                   selfAccessor: target.SelfAccessor)) {
      return false;
    }

    var elementType = target.ElementType;
    if (!target.HasExplicitTarget && elementType!.IsReadOnly) {
      return false;
    }

    if (!SchemaGeneratorUtil.TryGetBulkSpanMethod(
            elementType!,
            out var pluralLabel,
            out var extraFormatArg,
            target.SelfAccessor)) {
      if (elementType is IContainerMemberType {
              BulkStructKind: not parser.BulkStructKind.NONE,
              IsNullable: false,
              IsChild: false,
              IsIndexed: false,
          } bulkElement) {
        var spanArg = target.HasExplicitTarget || target.Kind == SequenceType.MUTABLE_ARRAY
            ? $"{spanText}.AsSpan()"
            : spanText;
        if (bulkElement.BulkStructKind == parser.BulkStructKind.MIXED_WIDTH) {
          sw.EnterBlock($"if (!{READER_}.IsOppositeEndiannessOfSystem)");
          sw.WriteLine($"{READER_}.ReadUnmanagedStructs({spanArg}, 1);");
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
          sw.WriteLine($"ref var e = ref {target.ReadIndexTarget}[i];");
          ElementCodegen.EmitReadExistingContainer(sw, bulkElement, "e", indexExpr: null);
          sw.ExitBlock();
          sw.ExitBlock();
          return true;
        }

        if (bulkElement.BulkFixedEndianness is { } fixedEndian) {
          sw.WriteLine(
              $"{READER_}.ReadFixedEndianUnmanagedStructs({spanArg}, {bulkElement.BulkComponentStride}, {SchemaGeneratorUtil.GetEndiannessName(fixedEndian)});");
        } else {
          sw.WriteLine(
              $"{READER_}.ReadUnmanagedStructs({spanArg}, {bulkElement.BulkComponentStride});");
        }
        return true;
      }

      return false;
    }

    var commaExtra = extraFormatArg != null ? $", {extraFormatArg}" : "";
    sw.WriteLine(
        $"{READER_}.Read{pluralLabel}({spanText}{commaExtra});");
    return true;
  }

  private static void EmitMultiDimReadLoops_(
      ISourceWriter sw,
      SequenceTarget target) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var elementType = target.ElementType;
    var rank = sequenceMemberType.ArrayRank;
    for (var d = 0; d < rank; ++d) {
      sw.EnterBlock($"for (var _d{d} = 0; _d{d} < {target.Target}.GetLength({d}); ++_d{d})");
    }

    SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignStart, READER_, target.SelfAccessor);
    var indices = string.Join(", ", System.Linq.Enumerable.Range(0, rank).Select(d => $"_d{d}"));
    var elemTarget = $"{target.Target}[{indices}]";
    if (elementType is IContainerMemberType containerElementType) {
      var elemTypeName = sequenceMemberType.ElementNonNullableQualifiedName;
      var requiresDiConstruction =
          (!containerElementType.ImplementsInstanceRead && containerElementType.HasStaticReadNew) ||
          containerElementType.DiConstructor is { HasDiConstructor: true, IsValid: true };
      if (requiresDiConstruction &&
          !containerElementType.IsChild &&
          !containerElementType.IsIndexed &&
          containerElementType.HasStaticReadNew) {
        sw.WriteLine(
            $"{elemTarget} = {elemTypeName}.ReadNew({READER_});");
      } else if (containerElementType.DiConstructor is { HasDiConstructor: true, IsValid: true }) {
        ElementCodegen.EmitReadNewContainer(
            sw,
            containerElementType,
            elemTypeName,
            "e",
            indexExpr: null,
            selfAccessor: target.SelfAccessor);
        sw.WriteLine($"{elemTarget} = e;");
      } else if (containerElementType.IsStruct && !containerElementType.IsNullable) {
        sw.WriteLine($"ref var e = ref {elemTarget};");
        ElementCodegen.EmitReadExistingContainer(
            sw,
            containerElementType,
            "e",
            indexExpr: null);
      } else {
        sw.WriteLine($"var e = {elemTarget};");
        if (!containerElementType.IsStruct && !containerElementType.IsReadOnly) {
          sw.EnterBlock("if (e == null)");
          sw.WriteLine($"e = new {sequenceMemberType.ElementNonNullableQualifiedName}();");
          sw.WriteLine($"{elemTarget} = e;");
          sw.ExitBlock();
        }
        ElementCodegen.EmitReadExistingContainer(
            sw,
            containerElementType,
            "e",
            indexExpr: null);
      }
    } else {
      ElementCodegen.EmitReadAssignedElement(
          sw,
          elementType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          $"{elemTarget} = ",
          ";",
          targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor));
    }
    SequenceCodegen.EmitElementAlign(sw, sequenceMemberType.ElementAlignEnd, READER_, target.SelfAccessor, guardNotEof: true);

    for (var d = 0; d < rank; ++d) {
      sw.ExitBlock();
    }
  }

  private static void EmitReadParallelPointerSequence_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      IOffset offset,
      SequenceTarget target) {
    var elemType = target.ElementType;
    var targetPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);
    var offsetsPath = target.FormatSelfPath(offset.OffsetMemberName!);
    var offsetsAccessExpr = CodegenFormatting.FormatSequenceElementAccess(
        "_offsets",
        offset.OffsetSequenceType,
        "i");
    var offsetsLengthProp = offset.OffsetSequenceType is SequenceType.MUTABLE_LIST
        ? "Count"
        : "Length";
    var writeTarget = target.NeedsSpanSafeDeferredPointerAssign
        ? target.WriteIndexExpr("i")
        : $"{target.ReadIndexTarget}[i]";

    sw.EnterBlock();
    sw.WriteLine($"var _offsets = {offsetsPath};");
    if (!(sequenceMemberType.LengthSourceType == SequenceCountType.OtherMember &&
          sequenceMemberType.LengthMember?.Name == offset.OffsetMemberName)) {
      sw.WriteLine($"Asserts.True(_offsets.{offsetsLengthProp} >= {target.LengthExpr});");
    }

    var pointerOriginExpr = CodegenFormatting.FormatPointerOriginExpr(
        offset.PointerOrigin,
        offset.PointerOriginMemberChain,
        target.SelfAccessor);

    if (offset.ResolverChain is { } resolverChain) {
      var resolverExpr = CodegenFormatting.FormatMemberAccess(
          resolverChain.RawPath,
          targetPrefix);
      sw.WriteLine($"var _outerBr = {READER_};");
      sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
      sw.WriteLine($"var ptr = {offsetsAccessExpr};");
      if (offset.NullValue is { } nullVal && offset.OffsetMemberType is { } ptrInt) {
        var nullValueExpr = CodegenFormatting.FormatNullSentinelLiteral(ptrInt, nullVal);
        sw.EnterBlock($"if (ptr == {nullValueExpr})");
        sw.WriteLine($"{writeTarget} = null;");
        sw.WriteLine("continue;");
        sw.ExitBlock();
        if (offset.NullIfZeroResolved) {
          var zeroCond = CodegenFormatting.FormatNullIfZeroResolvedCondition(
              "ptr",
              offset.AddressMask,
              pointerOriginExpr,
              isNotZero: false);
          sw.EnterBlock($"if ({zeroCond})");
          sw.WriteLine($"{writeTarget} = null;");
          sw.WriteLine("continue;");
          sw.ExitBlock();
        }
      }
      var resolvedAddrExpr = CodegenFormatting.FormatResolvedAddressExpr(
          "ptr",
          isConstOffset: false,
          offset.BytesPerUnit,
          offset.AddressMask,
          pointerOriginExpr,
          offset.OffsetBias,
          offset.ResolverAddressTypeQualifiedName);
      sw.WriteLine(
          $"var _resolved = {resolverExpr}.TryOpenReaderAt({resolvedAddrExpr}, out var _resolvedBr);");
      if (offset.NullValue != null) {
        sw.EnterBlock("if (_resolved && _resolvedBr != null)");
        if (target.NeedsSpanSafeDeferredPointerAssign) {
          sw.WriteLine($"{sequenceMemberType.ElementQualifiedName} _ptrElem = default!;");
          sw.EnterBlock("try");
          sw.WriteLine($"{READER_} = _resolvedBr;");
          ElementCodegen.EmitReadPointerElement(
              sw,
              elemType,
              sequenceMemberType.ElementNonNullableQualifiedName,
              "_ptrElem = ",
              ";",
              target.Member.IsShared,
              targetPrefix: targetPrefix,
              elementIndexExpr: "i");
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.WriteLine($"{READER_} = _outerBr;");
          sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
          sw.ExitBlock();
          sw.WriteLine($"{writeTarget} = _ptrElem;");
        } else {
          sw.EnterBlock("try");
          sw.WriteLine($"{READER_} = _resolvedBr;");
          ElementCodegen.EmitReadPointerElement(
              sw,
              elemType,
              sequenceMemberType.ElementNonNullableQualifiedName,
              $"{writeTarget} = ",
              ";",
              target.Member.IsShared,
              targetPrefix: targetPrefix,
              elementIndexExpr: "i");
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.WriteLine($"{READER_} = _outerBr;");
          sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
          sw.ExitBlock();
        }
        sw.ExitBlock();
        sw.EnterBlock("else");
        sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
        sw.WriteLine($"{writeTarget} = null;");
        sw.ExitBlock();
      } else {
        if (target.NeedsSpanSafeDeferredPointerAssign) {
          sw.WriteLine($"{sequenceMemberType.ElementQualifiedName} _ptrElem = default!;");
          sw.EnterBlock("try");
          sw.WriteLine("Asserts.True(_resolved && _resolvedBr != null);");
          sw.WriteLine($"{READER_} = _resolvedBr!;");
          ElementCodegen.EmitReadPointerElement(
              sw,
              elemType,
              sequenceMemberType.ElementNonNullableQualifiedName,
              "_ptrElem = ",
              ";",
              target.Member.IsShared,
              targetPrefix: targetPrefix,
              elementIndexExpr: "i");
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.WriteLine($"{READER_} = _outerBr;");
          sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
          sw.ExitBlock();
          sw.WriteLine($"{writeTarget} = _ptrElem;");
        } else {
          sw.EnterBlock("try");
          sw.WriteLine("Asserts.True(_resolved && _resolvedBr != null);");
          sw.WriteLine($"{READER_} = _resolvedBr!;");
          ElementCodegen.EmitReadPointerElement(
              sw,
              elemType,
              sequenceMemberType.ElementNonNullableQualifiedName,
              $"{writeTarget} = ",
              ";",
              target.Member.IsShared,
              targetPrefix: targetPrefix,
              elementIndexExpr: "i");
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.WriteLine($"{READER_} = _outerBr;");
          sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
          sw.ExitBlock();
        }
      }
      sw.ExitBlock();
      sw.ExitBlock();
      return;
    }

    sw.WriteLine($"var _prevPos = {READER_}.Position;");
    sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
    sw.WriteLine($"var ptr = {offsetsAccessExpr};");
    if (offset.NullValue is { } nullValue && offset.OffsetMemberType is { } ptrIntType) {
      var nullValueExpr = CodegenFormatting.FormatNullSentinelLiteral(
          ptrIntType,
          nullValue);
      sw.EnterBlock($"if (ptr == {nullValueExpr})");
      sw.WriteLine($"{writeTarget} = null;");
      sw.WriteLine("continue;");
      sw.ExitBlock();
      if (offset.NullIfZeroResolved) {
        var zeroCond = CodegenFormatting.FormatNullIfZeroResolvedCondition(
            "ptr",
            offset.AddressMask,
            pointerOriginExpr,
            isNotZero: false);
        sw.EnterBlock($"if ({zeroCond})");
        sw.WriteLine($"{writeTarget} = null;");
        sw.WriteLine("continue;");
        sw.ExitBlock();
      }
    }

    string? selfBaseExpr = null;
    if (offset.SelfRelative &&
        offset.OffsetMemberType is { } offIntType &&
        SizeUtil.TryGetSize(offIntType, out var offElemBytes)) {
      var cleanOffName = offset.OffsetMemberName!.TrimStart('@');
      selfBaseExpr = $"(_pos_{cleanOffName} + (long) i * {offElemBytes})";
    }

    var explicitBaseExpr = offset.BaseChain is { } baseChain
        ? target.FormatSelfPath(baseChain.RawPath)
        : null;
    var targetPosExpr = CodegenFormatting.FormatPointerTargetPositionExpr(
        "ptr",
        offset.OffsetMemberType,
        offset.BytesPerUnit,
        offset.AddressMask,
        pointerOriginExpr,
        offset.OffsetBias,
        offset.FromEnd,
        offset.SelfRelative,
        selfBaseExpr,
        explicitBaseExpr,
        READER_,
        wrapAdditionInParens: false);

    if (target.NeedsSpanSafeDeferredPointerAssign) {
      sw.WriteLine($"{sequenceMemberType.ElementQualifiedName} _ptrElem = default!;");
      sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
      ElementCodegen.EmitReadPointerElement(
          sw,
          elemType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          "_ptrElem = ",
          ";",
          target.Member.IsShared,
          targetPrefix: targetPrefix,
          elementIndexExpr: "i");
      sw.WriteLine($"{writeTarget} = _ptrElem;");
    } else {
      sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
      ElementCodegen.EmitReadPointerElement(
          sw,
          elemType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          $"{writeTarget} = ",
          ";",
          target.Member.IsShared,
          targetPrefix: targetPrefix,
          elementIndexExpr: "i");
    }
    sw.ExitBlock();
    sw.WriteLine($"{READER_}.Position = _prevPos;");
    sw.ExitBlock();
  }

  private static void EmitReadScopedToNextOffset_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ScopedToNextOffsetModel sliceModel,
      SequenceTarget target) {
    string ScaleExpr(string expr)
      => sliceModel.BytesPerUnit > 1
          ? CodegenFormatting.FormatScaledBytes(expr, sliceModel.BytesPerUnit)
          : $"(long) ({expr})";

    var offsetsExpr = target.FormatSelfPath(sliceModel.OffsetsMemberName);
    var offsetsLenProp = sliceModel.OffsetsSequenceKind is SequenceType.MUTABLE_LIST
                                                        or SequenceType.READ_ONLY_LIST
        ? "Count"
        : "Length";
    string OffsetAt(string indexVar)
      => CodegenFormatting.FormatSequenceElementAccess(
          "_offsets",
          sliceModel.OffsetsSequenceKind,
          indexVar);

    var fallbackEndExpr = sliceModel.EndOffsetMemberName is { } endName
        ? ScaleExpr(target.FormatSelfPath(endName))
        : sliceModel.TotalSizeMemberName is { } totalName
            ? ScaleExpr(target.FormatSelfPath(totalName))
            : $"{READER_}.Length";

    var lenBias = sliceModel.IncludedHeaderBytes != 0
        ? $" - ({sliceModel.IncludedHeaderBytes})"
        : "";
    var elemType = target.ElementType;
    var isByteArrayElem =
        elemType is ISequenceMemberType {
            SequenceType: SequenceType.MUTABLE_ARRAY,
            ElementType: IIntegerMemberType {
                PrimitiveType: SchemaPrimitiveType.Byte
            }
        };

    string zeroAssignExpr;
    if (sequenceMemberType.ElementType.IsNullable) {
      zeroAssignExpr = "null";
    } else if (isByteArrayElem) {
      zeroAssignExpr = "Array.Empty<byte>()";
    } else if (elemType is ISequenceMemberType innerSeqType) {
      zeroAssignExpr = innerSeqType.SequenceType switch {
          SequenceType.MUTABLE_ARRAY => $"Array.Empty<{innerSeqType.ElementQualifiedName}>()",
          SequenceType.MUTABLE_LIST => $"new {innerSeqType.NonNullableQualifiedName}()",
          SequenceType.IMMUTABLE_ARRAY => $"System.Collections.Immutable.ImmutableArray<{innerSeqType.ElementQualifiedName}>.Empty",
          _ => "default!",
      };
    } else if (elemType is IStringType) {
      zeroAssignExpr = "\"\"";
    } else {
      zeroAssignExpr = "default!";
    }

    var writeTarget = target.NeedsSpanSafeDeferredPointerAssign
        ? target.WriteIndexExpr("i")
        : $"{target.ReadIndexTarget}[i]";

    sw.EnterBlock();
    sw.WriteLine($"var _offsets = {offsetsExpr};");
    if (sliceModel.SiblingOffsets.Count > 0) {
      sw.WriteLine($"var _fallbackEnd = {fallbackEndExpr};");
    }
    sw.WriteLine($"var _prevPos = {READER_}.Position;");
    sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
    sw.WriteLine($"var _elemStart = {ScaleExpr(OffsetAt("i"))};");
    if (sliceModel.SkipZero) {
      sw.EnterBlock($"if ({OffsetAt("i")} == 0)");
      sw.WriteLine($"{writeTarget} = {zeroAssignExpr};");
      sw.WriteLine("continue;");
      sw.ExitBlock();
    }

    if (sliceModel.SiblingOffsets.Count > 0) {
      sw.WriteLine("var _elemEnd = _fallbackEnd;");
      sw.EnterBlock($"for (var _j = 0; _j < _offsets.{offsetsLenProp}; ++_j)");
      sw.WriteLine($"var _cand = {ScaleExpr(OffsetAt("_j"))};");
      sw.WriteLine("if (_cand > _elemStart && _cand < _elemEnd) { _elemEnd = _cand; }");
      sw.ExitBlock();
      for (var sIdx = 0; sIdx < sliceModel.SiblingOffsets.Count; ++sIdx) {
        var sib = sliceModel.SiblingOffsets[sIdx];
        if (!sib.IsValid) {
          continue;
        }
        var sibPathExpr = target.FormatSelfPath(sib.MemberName);
        if (!sib.IsSequence) {
          sw.EnterBlock();
          sw.WriteLine($"var _cand = {ScaleExpr(sibPathExpr)};");
          sw.WriteLine("if (_cand > _elemStart && _cand < _elemEnd) { _elemEnd = _cand; }");
          sw.ExitBlock();
        } else {
          var sibVar = $"_sibSeq{sIdx}";
          var sibLenProp = sib.SequenceKind is SequenceType.MUTABLE_LIST
                                            or SequenceType.READ_ONLY_LIST
              ? "Count"
              : "Length";
          var sibAccess = CodegenFormatting.FormatSequenceElementAccess(
              sibVar,
              sib.SequenceKind,
              "_k");
          sw.EnterBlock();
          sw.WriteLine($"var {sibVar} = {sibPathExpr};");
          sw.EnterBlock($"for (var _k = 0; _k < {sibVar}.{sibLenProp}; ++_k)");
          sw.WriteLine($"var _cand = {ScaleExpr(sibAccess)};");
          sw.WriteLine("if (_cand > _elemStart && _cand < _elemEnd) { _elemEnd = _cand; }");
          sw.ExitBlock();
          sw.ExitBlock();
        }
      }
    } else if (sliceModel.SkipZero) {
      sw.WriteLine("var _nextIdx = i + 1;");
      sw.WriteLine($"while (_nextIdx < _offsets.{offsetsLenProp} && {OffsetAt("_nextIdx")} == 0) {{ ++_nextIdx; }}");
      sw.WriteLine(
          $"var _elemEnd = _nextIdx < _offsets.{offsetsLenProp} ? {ScaleExpr(OffsetAt("_nextIdx"))} : {fallbackEndExpr};");
    } else {
      sw.WriteLine(
          $"var _elemEnd = i + 1 < _offsets.{offsetsLenProp} ? {ScaleExpr(OffsetAt("i + 1"))} : {fallbackEndExpr};");
    }
    sw.WriteLine($"var _elemLen = _elemEnd - _elemStart{lenBias};");
    sw.WriteLine("Asserts.True(_elemLen >= 0);");
    sw.WriteLine($"{sequenceMemberType.ElementQualifiedName} _sliceElem = default!;");
    sw.WriteLine($"{READER_}.Position = _elemStart;");
    sw.WriteLine($"var _sliceEnd = {READER_}.BeginScopedRead(_elemLen);");
    sw.EnterBlock("try");
    if (isByteArrayElem) {
      sw.WriteLine($"_sliceElem = {READER_}.ReadBytes({READER_}.Length);");
    } else {
      ElementCodegen.EmitReadPointerElement(
          sw,
          elemType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          "_sliceElem = ",
          ";",
          isShared: false,
          targetPrefix: CodegenFormatting.GetTargetPrefix(target.SelfAccessor),
          elementIndexExpr: "i");
    }
    sw.ExitBlock();
    sw.EnterBlock("finally");
    sw.WriteLine($"{READER_}.EndScopedRead();");
    sw.WriteLine($"{READER_}.Position = _sliceEnd;");
    sw.ExitBlock();
    sw.WriteLine($"{writeTarget} = _sliceElem;");
    sw.ExitBlock();
    sw.WriteLine($"{READER_}.Position = _prevPos;");
    sw.ExitBlock();
  }
}
