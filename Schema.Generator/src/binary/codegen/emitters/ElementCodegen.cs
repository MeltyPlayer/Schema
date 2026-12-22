using System;

using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class ElementCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadAssignedElement(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string assignPrefix,
      string assignSuffix,
      string? indexExpr = null,
      string targetPrefix = "this.",
      string? elementIndexExpr = null)
    => EmitReadElementCore_(
        sw,
        elementType,
        elemNonNullableQualifiedName,
        containerLocalName: "e",
        assignPrefix,
        assignSuffix,
        emitAssignAfterContainerRead: true,
        indexExpr,
        targetPrefix,
        elementIndexExpr);

  public static void EmitReadElementToLocal(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string varName,
      string? indexExpr = null,
      string targetPrefix = "this.",
      string? elementIndexExpr = null)
    => EmitReadElementCore_(
        sw,
        elementType,
        elemNonNullableQualifiedName,
        containerLocalName: varName,
        $"var {varName} = ",
        ";",
        emitAssignAfterContainerRead: false,
        indexExpr,
        targetPrefix,
        elementIndexExpr);

  private static void EmitReadElementCore_(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string containerLocalName,
      string assignPrefix,
      string assignSuffix,
      bool emitAssignAfterContainerRead,
      string? indexExpr,
      string targetPrefix,
      string? elementIndexExpr) {
    if (TryEmitReadScalarExpr(sw, elementType, out var readExpr, targetPrefix, elementIndexExpr ?? indexExpr)) {
      sw.WriteLine($"{assignPrefix}{readExpr}{assignSuffix}");
      return;
    }

    if (elementType is IContainerMemberType containerElementType) {
      EmitReadNewContainer(
          sw,
          containerElementType,
          elemNonNullableQualifiedName,
          containerLocalName,
          indexExpr,
          CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix));
      if (emitAssignAfterContainerRead) {
        sw.WriteLine($"{assignPrefix}{containerLocalName}{assignSuffix}");
      }
      return;
    }

    if (elementType is ISequenceMemberType innerSeq) {
      var seqVarName = emitAssignAfterContainerRead ? "_innerRow" : containerLocalName;
      EmitReadInnerSequenceToLocal_(sw, innerSeq, seqVarName, targetPrefix, elementIndexExpr ?? indexExpr);
      if (emitAssignAfterContainerRead) {
        sw.WriteLine($"{assignPrefix}{seqVarName}{assignSuffix}");
      }
      return;
    }

    if (elementType is ITupleMemberType tupleElementType) {
      TupleCodegen.EmitReadAssignedTuple(
          sw,
          tupleElementType,
          assignPrefix,
          assignSuffix,
          CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix));
      return;
    }

    throw new NotImplementedException();
  }

  private static void EmitReadInnerSequenceToLocal_(
      ISourceWriter sw,
      ISequenceMemberType innerSeq,
      string varName,
      string targetPrefix = "this.",
      string? elementIndexExpr = null) {
    var initExpr = innerSeq.SequenceType == SequenceType.MUTABLE_LIST
        ? $"new {innerSeq.NonNullableQualifiedName}()"
        : "default!";
    sw.WriteLine($"{innerSeq.NonNullableQualifiedName} {varName} = {initExpr};");
    var innerMember = SchemaValueMember.CreateSyntheticSequence("Inner", innerSeq);
    SequenceReadCodegen.EmitReadArray(
        sw,
        new SequenceTarget(
            innerMember,
            targetAccessor: varName,
            selfAccessor: CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix),
            elementIndexExpr: elementIndexExpr));
  }

  public static void EmitReadPointerElement(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string assignPrefix,
      string assignSuffix,
      bool isShared,
      string targetPrefix = "this.",
      string? elementIndexExpr = null) {
    if (isShared && elementType is IStringType stringElementType) {
      var readExpr = StringCodegen.EmitReadElementExpr(
          sw,
          stringElementType,
          includeOtherMemberLength: true,
          targetPrefix: targetPrefix,
          elementIndexExpr: elementIndexExpr);
      sw.WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();");
      sw.EnterBlock(
          $"if ({READER_}.TryGetShared<string>(_absPos, out var _shared))");
      sw.WriteLine($"{assignPrefix}_shared{assignSuffix}");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine($"var _str = {readExpr};");
      sw.WriteLine($"{READER_}.SetShared(_absPos, _str);");
      sw.WriteLine($"{assignPrefix}_str{assignSuffix}");
      sw.ExitBlock();
      return;
    }

    if (isShared && elementType is IContainerMemberType sharedContainerType) {
      sw.WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();");
      sw.EnterBlock(
          $"if ({READER_}.TryGetShared<{elemNonNullableQualifiedName}>(_absPos, out var _shared))");
      sw.WriteLine($"{assignPrefix}_shared{assignSuffix}");
      sw.ExitBlock();
      sw.EnterBlock("else");
      if (!sharedContainerType.ImplementsInstanceRead &&
          sharedContainerType.HasStaticReadNew) {
        sw.WriteLine($"var e = {elemNonNullableQualifiedName}.ReadNew({READER_});");
        sw.WriteLine($"{READER_}.SetShared(_absPos, e);");
      } else {
        if (sharedContainerType.DiConstructor is { HasDiConstructor: true, IsValid: true } diCtor) {
          ProvideCodegen.WriteDiConstructorLocals(sw, diCtor, READER_, "_elemDi_");
          sw.WriteLine(
              $"var e = {SharedCodegenHelpers.FormatDiConstructorCall(elemNonNullableQualifiedName, diCtor.Params, "_elemDi_")};");
        } else {
          sw.WriteLine($"var e = new {elemNonNullableQualifiedName}();");
        }
        sw.WriteLine($"{READER_}.SetShared(_absPos, e);");
        EmitReadExistingContainer(
            sw,
            sharedContainerType,
            "e",
            sharedContainerType.IsIndexed ? "i" : null);
      }
      sw.WriteLine($"{assignPrefix}e{assignSuffix}");
      sw.ExitBlock();
      return;
    }

    var indexExpr = elementType is IContainerMemberType { IsIndexed: true }
        ? "i"
        : null;
    EmitReadAssignedElement(
        sw,
        elementType,
        elemNonNullableQualifiedName,
        assignPrefix,
        assignSuffix,
        indexExpr,
        targetPrefix,
        elementIndexExpr);
  }

  public static bool TryEmitReadScalarExpr(
      ISourceWriter sw,
      IMemberType? elementType,
      out string expr,
      string targetPrefix = "this.",
      string? elementIndexExpr = null) {
    switch (elementType) {
      case IPrimitiveMemberType:
      case IKnownStructMemberType: {
        expr = PrimitiveCodegen.GetReadOneViaMethodText(elementType, targetPrefix);
        return true;
      }
      case IStringType stringElementType: {
        expr = StringCodegen.EmitReadElementExpr(
            sw,
            stringElementType,
            includeOtherMemberLength: true,
            targetPrefix: targetPrefix,
            elementIndexExpr: elementIndexExpr);
        return true;
      }
      default: {
        expr = "";
        return false;
      }
    }
  }

  public static void EmitReadNewContainer(
      ISourceWriter sw,
      IContainerMemberType containerElementType,
      string elemNonNullableQualifiedName,
      string varName,
      string? indexExpr,
      string selfAccessor = "this") {
    var hasDiCtor = containerElementType.DiConstructor is {
                        HasDiConstructor: true,
                        IsValid: true
                    };
    var requiresDiConstruction =
        hasDiCtor || !containerElementType.HasAccessibleParameterlessCtor;
    if ((!containerElementType.ImplementsInstanceRead &&
         containerElementType.HasStaticReadNew) ||
        (requiresDiConstruction &&
         !containerElementType.IsChild &&
         !containerElementType.IsIndexed &&
         containerElementType.HasStaticReadNew)) {
      sw.WriteLine($"var {varName} = {elemNonNullableQualifiedName}.ReadNew({READER_});");
      return;
    }

    if (hasDiCtor) {
      ProvideCodegen.WriteDiConstructorLocals(
          sw,
          containerElementType.DiConstructor!,
          READER_,
          "_elemDi_");
      sw.WriteLine(
          $"var {varName} = {SharedCodegenHelpers.FormatDiConstructorCall(elemNonNullableQualifiedName, containerElementType.DiConstructor!.Params, "_elemDi_")};");
      EmitReadExistingContainer(sw, containerElementType, varName, indexExpr, selfAccessor);
      return;
    }

    sw.WriteLine($"var {varName} = new {elemNonNullableQualifiedName}();");
    EmitReadExistingContainer(sw, containerElementType, varName, indexExpr, selfAccessor);
  }

  public static void EmitReadExistingContainer(
      ISourceWriter sw,
      IContainerMemberType containerElementType,
      string varName,
      string? indexExpr,
      string selfAccessor = "this") {
    if (containerElementType.IsChild) {
      sw.WriteLine($"{varName}.Parent = {selfAccessor};");
    }
    if (containerElementType.IsIndexed && indexExpr != null) {
      sw.WriteLine($"{varName}.Index = {indexExpr};");
    }
    sw.WriteLine($"{varName}.Read({READER_});");
  }

  public static void EmitWriteElementValue(
      ISourceWriter sw,
      IMemberType? elementType,
      string writerName,
      string valueExpr,
      string? indexExpr = null,
      bool stringDefaultUnspecifiedAsRaw = false,
      string selfAccessor = "this") {
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(primitiveElementType, valueExpr, writerName, selfAccessor)};");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        sw.WriteLine(
            $"{KnownStructCodegen.GetWriteKnownStructText(knownStructElementType, valueExpr, writerName, selfAccessor)};");
        break;
      }
      case ITupleMemberType tupleElementType: {
        TupleCodegen.EmitWriteTupleValue(
            sw,
            tupleElementType,
            writerName,
            valueExpr,
            selfAccessor);
        break;
      }
      case IStringType stringElementType: {
        StringCodegen.EmitWriteStringValue(
            sw,
            stringElementType,
            valueExpr,
            writerName,
            defaultUnspecifiedAsRaw: stringDefaultUnspecifiedAsRaw);
        break;
      }
      case IContainerMemberType containerElementType: {
        if (containerElementType.IsChild) {
          sw.WriteLine($"{valueExpr}.Parent = {selfAccessor};");
        }
        if (containerElementType.IsIndexed && indexExpr != null) {
          sw.WriteLine($"{valueExpr}.Index = {indexExpr};");
        }
        sw.WriteLine($"{valueExpr}.Write({writerName});");
        break;
      }
      case ISequenceMemberType innerSeq: {
        var innerMember = SchemaValueMember.CreateSyntheticSequence("Inner", innerSeq);
        SequenceCodegen.EmitWriteImmediateLength(
            sw,
            innerMember,
            innerSeq,
            writerName,
            selfAccessor: selfAccessor,
            explicitTargetAccessor: valueExpr);
        SequenceWriteCodegen.EmitWriteArray(
            sw,
            new SequenceTarget(innerMember, targetAccessor: valueExpr, selfAccessor: selfAccessor),
            writerName);
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
  }
}
