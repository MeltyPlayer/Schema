using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.parser;

internal static class ContainerMemberParser {
  public static bool ValidateConvertibilityIfContainer(
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      ITypeInfo? memberTypeInfo,
      bool hasSwitchOn) {
    if (hasSwitchOn ||
        memberBetterSymbol.Symbol.HasAttribute<BinaryConverterAttribute>() ||
        memberBetterSymbol.HasAttribute<ChunkCaseAttribute>() ||
        memberBetterSymbol.HasAttribute<ChunkDefaultAttribute>()) {
      return true;
    }

    return ValidateTypeConvertibility_(
        containerTypeSymbol,
        memberBetterSymbol,
        memberTypeInfo,
        isInsideTuple: false);
  }

  private static bool ValidateTypeConvertibility_(
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      ITypeInfo? typeInfo,
      bool isInsideTuple) {
    if (typeInfo is ITupleTypeInfo tupleTypeInfo) {
      var allValid = true;
      foreach (var elem in tupleTypeInfo.Elements) {
        if (!ValidateTypeConvertibility_(
                containerTypeSymbol,
                memberBetterSymbol,
                elem.TypeInfo,
                isInsideTuple: true)) {
          allValid = false;
        }
      }
      return allValid;
    }

    if (typeInfo is IContainerTypeInfo containerTypeInfo &&
        !MemberReferenceUtil.IsKnownStruct(containerTypeInfo.TypeSymbol, out _)) {
      if (isInsideTuple &&
          !containerTypeInfo.TypeSymbol.IsBinarySerializable() &&
          !containerTypeInfo.TypeSymbol.IsBinaryDeserializable()) {
        // Handled by TupleValidator with TUPLE_UNSUPPORTED_ELEMENT_TYPE_RULE.
        return true;
      }

      if (!containerTypeInfo.TypeSymbol.IsAtLeastAsBinaryConvertibleAs(
              containerTypeSymbol)) {
        memberBetterSymbol.ReportDiagnostic(
            Rules.ContainerMemberBinaryConvertabilityNeedsToSatisfyParent);
        return false;
      }
    }

    return true;
  }

  public static IMemberType ApplyChildRelation(
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      ITypeInfo targetTypeInfo,
      IMemberType targetMemberType) {
    if (targetMemberType is ContainerMemberType containerMemberType &&
        targetTypeInfo.TypeSymbol.IsChild(out var expectedParentTypeSymbol)) {
      if (containerTypeSymbol.Implements(expectedParentTypeSymbol)) {
        return containerMemberType with { IsChild = true };
      }

      memberBetterSymbol.ReportDiagnostic(
          Rules.ChildTypeCanOnlyBeContainedInParent);
    }

    return targetMemberType;
  }
}
