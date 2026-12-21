using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.diagnostics;


namespace schema.binary.parser.asserts;

internal class SupportedElementTypeAsserter {
  public void AssertElementTypesAreSupported(
      IDiagnosticReporter diagnosticReporter,
      ITypeSymbol containerTypeV2,
      ITypeInfo memberTypeInfo,
      IMemberType memberType,
      bool isChunkMember = false) {
    if (memberType is not ISequenceMemberType sequenceMemberType ||
        memberTypeInfo is not ISequenceTypeInfo sequenceTypeInfo) {
      return;
    }

    // Allow any type in sequence, assume it will be handled by the implementation.
    if (isChunkMember ||
        sequenceMemberType.SwitchOnElements != null ||
        sequenceMemberType.SequenceType is SequenceType.MUTABLE_SEQUENCE
                                        or SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE
                                        or SequenceType.READ_ONLY_SEQUENCE) {
      return;
    }

    if (sequenceMemberType.SequenceType == SequenceType.MULTI_DIM_ARRAY &&
        sequenceMemberType.LengthSourceType != SequenceCountType.ReadOnly) {
      diagnosticReporter.ReportDiagnostic(Rules.UnsupportedArrayType);
      return;
    }

    var elementTypeInfo = sequenceTypeInfo.ElementTypeInfo;
    if (elementTypeInfo is IContainerTypeInfo elementContainerTypeInfo) {
      var elementContainerTypeV2 = elementContainerTypeInfo.TypeSymbol;
      if (sequenceMemberType.ElementType is not IKnownStructMemberType &&
          !elementContainerTypeV2.IsAtLeastAsBinaryConvertibleAs(
              containerTypeV2)) {
        diagnosticReporter.ReportDiagnostic(
            Rules.ElementBinaryConvertabilityNeedsToSatisfyParent);
      }
    } else if (elementTypeInfo is ITupleTypeInfo tupleTypeInfo) {
      AssertTupleElementConvertibility_(
          diagnosticReporter,
          containerTypeV2,
          tupleTypeInfo);
    } else {
      if (elementTypeInfo.Kind == SchemaTypeKind.SEQUENCE) {
        var isPreallocatedJagged =
            sequenceTypeInfo.SequenceType == SequenceType.MUTABLE_ARRAY &&
            sequenceMemberType.LengthSourceType == SequenceCountType.ReadOnly &&
            elementTypeInfo is ISequenceTypeInfo {
                SequenceType: SequenceType.MUTABLE_ARRAY or SequenceType.MEMORY,
                ElementTypeInfo: var innerElementTypeInfo
            } &&
            innerElementTypeInfo.Kind != SchemaTypeKind.SEQUENCE;
        var isDynamicJagged =
            sequenceMemberType.ElementType is ISequenceMemberType {
                LengthSourceType: not (SequenceCountType.Unspecified or SequenceCountType.ReadOnly)
            } &&
            elementTypeInfo is ISequenceTypeInfo {
                SequenceType: SequenceType.MUTABLE_ARRAY
                              or SequenceType.MUTABLE_LIST
                              or SequenceType.MEMORY,
                ElementTypeInfo: var dynInnerElemInfo
            } &&
            dynInnerElemInfo.Kind != SchemaTypeKind.SEQUENCE;
        if (!isPreallocatedJagged && !isDynamicJagged) {
          diagnosticReporter.ReportDiagnostic(Rules.UnsupportedArrayType);
        } else if (elementTypeInfo is ISequenceTypeInfo {
                       ElementTypeInfo: IContainerTypeInfo innerContainerTypeInfo
                   } &&
                   (sequenceMemberType.ElementType as ISequenceMemberType)?.ElementType is not IKnownStructMemberType &&
                   !innerContainerTypeInfo.TypeSymbol
                                          .IsAtLeastAsBinaryConvertibleAs(
                                              containerTypeV2)) {
          diagnosticReporter.ReportDiagnostic(
              Rules.ElementBinaryConvertabilityNeedsToSatisfyParent);
        }
      }
    }
  }

  private static void AssertTupleElementConvertibility_(
      IDiagnosticReporter diagnosticReporter,
      ITypeSymbol containerTypeV2,
      ITupleTypeInfo tupleTypeInfo) {
    foreach (var elem in tupleTypeInfo.Elements) {
      if (elem.TypeInfo is ITupleTypeInfo nestedTuple) {
        AssertTupleElementConvertibility_(
            diagnosticReporter,
            containerTypeV2,
            nestedTuple);
        continue;
      }

      if (elem.TypeInfo is IContainerTypeInfo elemContainer &&
          !MemberReferenceUtil.IsKnownStruct(elemContainer.TypeSymbol, out _) &&
          !elemContainer.TypeSymbol.IsAtLeastAsBinaryConvertibleAs(containerTypeV2)) {
        diagnosticReporter.ReportDiagnostic(
            Rules.ElementBinaryConvertabilityNeedsToSatisfyParent);
      }
    }
  }
}