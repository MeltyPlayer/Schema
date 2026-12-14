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
    if (!hasSwitchOn &&
        !memberBetterSymbol.Symbol.HasAttribute<BinaryConverterAttribute>() &&
        !memberBetterSymbol.HasAttribute<ChunkCaseAttribute>() &&
        !memberBetterSymbol.HasAttribute<ChunkDefaultAttribute>() &&
        memberTypeInfo is IContainerTypeInfo containerTypeInfo &&
        !MemberReferenceUtil.IsKnownStruct(containerTypeInfo.TypeSymbol, out _) &&
        !memberTypeInfo.TypeSymbol.IsAtLeastAsBinaryConvertibleAs(
            containerTypeSymbol)) {
      memberBetterSymbol.ReportDiagnostic(
          Rules.ContainerMemberBinaryConvertabilityNeedsToSatisfyParent);
      return false;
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
