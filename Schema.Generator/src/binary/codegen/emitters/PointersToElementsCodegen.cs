using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class PointersToElementsCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;
  private const string WRITER_ = BinarySchemaWriterGenerator.WRITER;

  public static void EmitReadArray(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      SequenceTarget target) {
    var ptrReadMethod =
        SchemaGeneratorUtil.GetIntLabel(pointersToElements.PointerType);

    var elementType = target.ElementType;
    var pointerOriginExpr = CodegenFormatting.FormatPointerOriginExpr(
        pointersToElements.PointerOrigin,
        pointersToElements.PointerOriginMemberChain,
        target.SelfAccessor);

    sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
    if (pointersToElements.SelfRelative) {
      sw.WriteLine($"var _ptrPos = {READER_}.Position;");
    }
    sw.WriteLine($"var ptr = {READER_}.Read{ptrReadMethod}();");
    if (pointersToElements.NullValue is { } nullValue) {
      var nullValueExpr = CodegenFormatting.FormatNullSentinelLiteral(
          pointersToElements.PointerType,
          nullValue);
      sw.EnterBlock($"if (ptr == {nullValueExpr})");
      if (target.NeedsSpanSafeDeferredPointerAssign) {
        sw.WriteLine($"{target.WriteIndexExpr("i")} = null;");
      } else {
        sw.WriteLine($"{target.Target}[i] = null;");
      }
      sw.WriteLine("continue;");
      sw.ExitBlock();

      if (pointersToElements.NullIfZeroResolved) {
        var zeroCond = CodegenFormatting.FormatNullIfZeroResolvedCondition(
            "ptr",
            pointersToElements.AddressMask,
            pointerOriginExpr,
            isNotZero: false);
        sw.EnterBlock($"if ({zeroCond})");
        if (target.NeedsSpanSafeDeferredPointerAssign) {
          sw.WriteLine($"{target.WriteIndexExpr("i")} = null;");
        } else {
          sw.WriteLine($"{target.Target}[i] = null;");
        }
        sw.WriteLine("continue;");
        sw.ExitBlock();
      }
    }

    var targetPrefix = target.SelfAccessor == "_m_" ? "_m_" : "this.";
    if (pointersToElements.ResolverChain is { } resolverChain) {
      var resolverExpr = new MemberAccessContext(target.SelfAccessor).FormatMember(
          resolverChain.RawPath);
      var resolvedAddrExpr = CodegenFormatting.FormatResolvedAddressExpr(
          "ptr",
          isConstOffset: false,
          pointersToElements.BytesPerUnit,
          pointersToElements.AddressMask,
          pointerOriginExpr,
          pointersToElements.OffsetBias,
          pointersToElements.ResolverAddressTypeQualifiedName);

      var nullAssign = target.NeedsSpanSafeDeferredPointerAssign
          ? target.WriteIndexExpr("i")
          : $"{target.Target}[i]";
      SharedCodegenHelpers.EmitResolvedReaderScope(
          sw,
          READER_,
          resolverExpr,
          resolvedAddrExpr,
          pointersToElements.NullValue != null,
          () => {
            if (target.NeedsSpanSafeDeferredPointerAssign) {
              sw.WriteLine($"{sequenceMemberType.ElementQualifiedName} _ptrElem = default!;");
              ElementCodegen.EmitReadPointerElement(
                  sw,
                  elementType,
                  sequenceMemberType.ElementNonNullableQualifiedName,
                  "_ptrElem = ",
                  ";",
                  member.IsShared,
                  targetPrefix: targetPrefix);
              sw.WriteLine($"{target.WriteIndexExpr("i")} = _ptrElem;");
            } else {
              ElementCodegen.EmitReadPointerElement(
                  sw,
                  elementType,
                  sequenceMemberType.ElementNonNullableQualifiedName,
                  $"{target.Target}[i] = ",
                  ";",
                  member.IsShared,
                  targetPrefix: targetPrefix);
            }
          },
          pointersToElements.NullValue != null
              ? () => sw.WriteLine($"{nullAssign} = null;")
              : null);
      sw.ExitBlock();
      return;
    }

    var targetPosExpr = ComputeReadTargetPosExpr_(pointersToElements, target);

    if (target.NeedsSpanSafeDeferredPointerAssign) {
      sw.WriteLine($"{sequenceMemberType.ElementQualifiedName} _ptrElem = default!;");
      sw.WriteLine($"var _prevPos = {READER_}.Position;");
      sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
      ElementCodegen.EmitReadPointerElement(
          sw,
          elementType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          "_ptrElem = ",
          ";",
          member.IsShared,
          targetPrefix: targetPrefix);
      sw.WriteLine($"{READER_}.Position = _prevPos;");
      sw.WriteLine($"{target.WriteIndexExpr("i")} = _ptrElem;");
    } else {
      sw.WriteLine($"var _prevPos = {READER_}.Position;");
      sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
      ElementCodegen.EmitReadPointerElement(
          sw,
          elementType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          $"{target.Target}[i] = ",
          ";",
          member.IsShared,
          targetPrefix: targetPrefix);
      sw.WriteLine($"{READER_}.Position = _prevPos;");
    }
    sw.ExitBlock();
  }

  public static void EmitReadUntilSentinel(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      UntilModel until,
      SequenceTarget target) {
    var ptrReadMethod =
        SchemaGeneratorUtil.GetIntLabel(pointersToElements.PointerType);
    var sequenceType = target.Kind;
    var elementType = target.ElementType;
    var qualifiedElementName = sequenceMemberType.ElementQualifiedName;
    var memberAccessor = target.MemberAccessor;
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

    var isIndexed = elementType is IContainerMemberType { IsIndexed: true };
    if (isIndexed) {
      sw.WriteLine("var i = 0;");
    }

    var pointerOriginExpr = CodegenFormatting.FormatPointerOriginExpr(
        pointersToElements.PointerOrigin,
        pointersToElements.PointerOriginMemberChain,
        target.SelfAccessor);

    sw.EnterBlock("while (true)");
    if (pointersToElements.SelfRelative) {
      sw.WriteLine($"var _ptrPos = {READER_}.Position;");
    }
    sw.WriteLine($"var ptr = {READER_}.Read{ptrReadMethod}();");
    sw.EnterBlock($"if (ptr == {until.SentinelLiteral})");
    sw.WriteLine("break;");
    sw.ExitBlock();

    if (pointersToElements.NullValue is { } nullValue) {
      var nullValueExpr = CodegenFormatting.FormatNullSentinelLiteral(
          pointersToElements.PointerType,
          nullValue);
      sw.EnterBlock($"if (ptr == {nullValueExpr})");
      sw.WriteLine($"{listTarget}.Add(null);");
      if (isIndexed) {
        sw.WriteLine("++i;");
      }
      sw.WriteLine("continue;");
      sw.ExitBlock();

      if (pointersToElements.NullIfZeroResolved) {
        var zeroCond = CodegenFormatting.FormatNullIfZeroResolvedCondition(
            "ptr",
            pointersToElements.AddressMask,
            pointerOriginExpr,
            isNotZero: false);
        sw.EnterBlock($"if ({zeroCond})");
        sw.WriteLine($"{listTarget}.Add(null);");
        if (isIndexed) {
          sw.WriteLine("++i;");
        }
        sw.WriteLine("continue;");
        sw.ExitBlock();
      }
    }

    if (pointersToElements.ResolverChain is { } resolverChain) {
      var resolverExpr = new MemberAccessContext(target.SelfAccessor).FormatMember(
          resolverChain.RawPath);
      var resolvedAddrExpr = CodegenFormatting.FormatResolvedAddressExpr(
          "ptr",
          isConstOffset: false,
          pointersToElements.BytesPerUnit,
          pointersToElements.AddressMask,
          pointerOriginExpr,
          pointersToElements.OffsetBias,
          pointersToElements.ResolverAddressTypeQualifiedName);

      var targetPrefix = target.SelfAccessor == "_m_" ? "_m_" : "this.";
      SharedCodegenHelpers.EmitResolvedReaderScope(
          sw,
          READER_,
          resolverExpr,
          resolvedAddrExpr,
          pointersToElements.NullValue != null,
          () => {
            sw.WriteLine($"{qualifiedElementName} _ptrElem = default!;");
            EmitReadElementWithIndex_(
                sw,
                elementType,
                sequenceMemberType.ElementNonNullableQualifiedName,
                "_ptrElem = ",
                ";",
                member.IsShared,
                isIndexed ? "i" : null,
                targetPrefix);
            sw.WriteLine($"{listTarget}.Add(_ptrElem);");
          },
          pointersToElements.NullValue != null
              ? () => sw.WriteLine($"{listTarget}.Add(null);")
              : null);
      if (isIndexed) {
        sw.WriteLine("++i;");
      }
      sw.ExitBlock();
      if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
        sw.WriteLine($"{memberAccessor} = SequencesUtil.DrainToImmutable({listTarget});");
      } else {
        target.EmitCommitFromList(sw, listTarget);
      }
      sw.ExitBlock();
      return;
    }

    var targetPosExpr = ComputeReadTargetPosExpr_(pointersToElements, target);
    sw.WriteLine($"{qualifiedElementName} _ptrElem = default!;");
    sw.WriteLine($"var _prevPos = {READER_}.Position;");
    sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
    EmitReadElementWithIndex_(
        sw,
        elementType,
        sequenceMemberType.ElementNonNullableQualifiedName,
        "_ptrElem = ",
        ";",
        member.IsShared,
        isIndexed ? "i" : null,
        target.SelfAccessor == "_m_" ? "_m_" : "this.");
    sw.WriteLine($"{READER_}.Position = _prevPos;");
    sw.WriteLine($"{listTarget}.Add(_ptrElem);");
    if (isIndexed) {
      sw.WriteLine("++i;");
    }
    sw.ExitBlock();

    if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine($"{memberAccessor} = SequencesUtil.DrainToImmutable({listTarget});");
    } else {
      target.EmitCommitFromList(sw, listTarget);
    }
    sw.ExitBlock();
  }

  private static string ComputeReadTargetPosExpr_(
      PointersToElementsModel pointersToElements,
      SequenceTarget target) {
    var access = new MemberAccessContext(target.SelfAccessor);
    var explicitBaseExpr = pointersToElements.BaseChain is { } ptrsBaseChain
        ? access.FormatMember(ptrsBaseChain.RawPath)
        : null;
    var pointerOriginExpr = CodegenFormatting.FormatPointerOriginExpr(
        pointersToElements.PointerOrigin,
        pointersToElements.PointerOriginMemberChain,
        target.SelfAccessor);
    return CodegenFormatting.FormatPointerTargetPositionExpr(
        "ptr",
        pointersToElements.PointerType,
        pointersToElements.BytesPerUnit,
        pointersToElements.AddressMask,
        pointerOriginExpr,
        pointersToElements.OffsetBias,
        pointersToElements.FromEnd,
        pointersToElements.SelfRelative,
        "_ptrPos",
        explicitBaseExpr,
        READER_,
        wrapAdditionInParens: false);
  }

  private static void EmitReadElementWithIndex_(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string assignPrefix,
      string assignSuffix,
      bool isShared,
      string? indexExpr,
      string targetPrefix = "this.") {
    if (isShared || indexExpr is null or "i") {
      ElementCodegen.EmitReadPointerElement(
          sw,
          elementType,
          elemNonNullableQualifiedName,
          assignPrefix,
          assignSuffix,
          isShared,
          targetPrefix: targetPrefix);
      return;
    }

    ElementCodegen.EmitReadAssignedElement(
        sw,
        elementType,
        elemNonNullableQualifiedName,
        assignPrefix,
        assignSuffix,
        indexExpr,
        targetPrefix: targetPrefix);
  }

  public static void EmitWriteArray(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      SequenceTarget target,
      string writerName) {
    var elementType = target.ElementType;

    var arrayLengthName = sequenceMemberType.LengthName;
    var ptrIntType = pointersToElements.PointerType;
    var isNullableElement =
        pointersToElements.NullValue != null || (elementType?.IsNullable ?? false);
    var isValueTypeElement =
        elementType is IPrimitiveMemberType or IKnownStructMemberType or ITupleMemberType
            or IContainerMemberType { IsStruct: true };
    var cleanName = member.Name.TrimStart('@');
    var countVar = $"_ptrsCount_{cleanName}";
    var ptrsVar = $"_ptrs_{cleanName}";

    sw.EnterBlock();
    sw.WriteLine($"var {countVar} = {target.MemberAccessor}.{arrayLengthName};");
    sw.WriteLine(
        $"var {ptrsVar} = {countVar} == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent({countVar});");
    sw.EnterBlock("try");

    var originExpr = CodegenFormatting.FormatPointerOriginExpr(
        pointersToElements.PointerOrigin,
        pointersToElements.PointerOriginMemberChain,
        target.SelfAccessor);

    void WritePointerForLabel()
      => sw.WriteLine(CodegenFormatting.FormatWritePointerToCall(
          writerName,
          ptrIntType,
          isLabelTarget: true,
          "_label",
          targetHops: 0,
          pointersToElements.SelfRelative,
          pointersToElements.BaseChain,
          pointersToElements.BaseDeferred,
          pointersToElements.BaseLabel,
          pointersToElements.BytesPerUnit,
          pointersToElements.OffsetBias,
          originExpr));

    sw.EnterBlock($"for (var i = 0; i < {countVar}; ++i)");
    if (isNullableElement) {
      var nullValue = pointersToElements.NullValue ?? 0L;
      sw.EnterBlock($"if ({target.WriteIndexExpr("i")} == null)");
      sw.WriteLine(
          $"{PrimitiveCodegen.GetNullWritePrimitiveText(ptrIntType, nullValue, writerName)};");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine($"var _label = {writerName}.CreateLabel();");
      sw.WriteLine($"{ptrsVar}[i] = _label;");
      WritePointerForLabel();
      sw.ExitBlock();
    } else {
      sw.WriteLine($"var _label = {writerName}.CreateLabel();");
      sw.WriteLine($"{ptrsVar}[i] = _label;");
      WritePointerForLabel();
    }
    sw.ExitBlock();

    if (sequenceMemberType.Until is { IncludeTerminator: false } sentinelUntil) {
      sw.WriteLine(
          $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(new IntegerMemberType(ptrIntType.AsPrimitiveType(), false, false, false, default, "", false, default, default, null, null), sentinelUntil.SentinelLiteral!, writerName)};");
    }

    sw.EnterBlock($"for (var i = 0; i < {countVar}; ++i)");
    if (isNullableElement && isValueTypeElement) {
      sw.WriteLine($"var _nullableElem = {target.WriteIndexExpr("i")};");
      sw.EnterBlock("if (_nullableElem == null)");
      sw.WriteLine("continue;");
      sw.ExitBlock();
      sw.WriteLine("var e = _nullableElem.Value;");
    } else {
      sw.WriteLine($"var e = {target.WriteIndexExpr("i")};");
      if (isNullableElement) {
        sw.EnterBlock("if (e == null)");
        sw.WriteLine("continue;");
        sw.ExitBlock();
      }
    }

    sw.WriteLine($"var _label = {ptrsVar}[i];");
    var isChild = elementType is IContainerMemberType { IsChild: true };
    var isIndexed = elementType is IContainerMemberType { IsIndexed: true };
    var deferredKey = member.DeferredKey;
    var hasDeferred = !deferredKey.IsEmpty;

    if (member.IsShared) {
      sw.EnterBlock(
          $"if ({writerName}.TryBeginSharedWrite(e, out var _shared))");
    }

    var elemWriterName = hasDeferred
        ? CodegenFormatting.GetInnerWriterName(writerName, WRITER_)
        : writerName;

    var deferredSelfExpr = target.SelfAccessor;
    var deferredElemExpr = "e";
    var deferredLabelExpr = "_label";
    var deferredSharedExpr = "_shared";
    var idxExpr = "i";

    if (hasDeferred) {
      var needsSelf =
          isChild ||
          member.Endianness is { Kind: EndiannessBindingKind.DYNAMIC_MEMBER } ||
          elementType is IPrimitiveMemberType { DynamicFormatNumberChain: not null } ||
          elementType is IIntegerMemberType { DynamicFormatWidthChain: not null } ||
          elementType is IKnownStructMemberType { DynamicFormatNumberChain: not null };

      var stateArgs = new System.Collections.Generic.List<string>(5) {
          $"Elem: e",
          $"Label: _label",
      };
      deferredElemExpr = "_s.Elem";
      deferredLabelExpr = "_s.Label";
      if (member.IsShared) {
        stateArgs.Add("Shared: _shared");
        deferredSharedExpr = "_s.Shared";
      }
      if (isIndexed) {
        stateArgs.Add("Index: i");
        idxExpr = "_s.Index";
      }
      if (needsSelf) {
        stateArgs.Add($"Self: {target.SelfAccessor}");
        deferredSelfExpr = "_s.Self";
      }

      var stateExpr = string.Join(", ", stateArgs);
      sw.EnterBlock(
          $"{writerName}.DeferTo({CodegenFormatting.FormatSchemaKeyArgument(deferredKey)}, ({stateExpr}), static ({elemWriterName}, _s) =>");
      if (member.Endianness != null) {
        sw.WriteLine(
            $"{elemWriterName}.PushMemberEndianness({CodegenFormatting.FormatEndiannessArg(member.Endianness, deferredSelfExpr)});");
      }
    }

    if (member.IsShared) {
      sw.WriteLine($"{elemWriterName}.BeginSharedWrite({deferredSharedExpr});");
    }

    sw.WriteLine($"{elemWriterName}.MarkLabel({deferredLabelExpr});");

    ElementCodegen.EmitWriteElementValue(
        sw,
        elementType,
        elemWriterName,
        deferredElemExpr,
        idxExpr,
        stringDefaultUnspecifiedAsRaw: false,
        selfAccessor: deferredSelfExpr);

    if (member.IsShared) {
      sw.WriteLine($"{elemWriterName}.EndSharedWrite({deferredSharedExpr});");
    }

    if (hasDeferred) {
      if (member.Endianness != null) {
        sw.WriteLine($"{elemWriterName}.PopEndianness();");
      }
      sw.ExitBlock(");");
    }

    if (member.IsShared) {
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine($"{writerName}.AliasLabelToSharedStart(_label, _shared);");
      sw.ExitBlock();
    }

    sw.ExitBlock();
    sw.ExitBlock();
    sw.EnterBlock("finally");
    sw.EnterBlock($"if ({countVar} > 0)");
    sw.WriteLine($"System.Buffers.ArrayPool<WriterLabel>.Shared.Return({ptrsVar});");
    sw.ExitBlock();
    sw.ExitBlock();
    sw.ExitBlock();
  }
}

