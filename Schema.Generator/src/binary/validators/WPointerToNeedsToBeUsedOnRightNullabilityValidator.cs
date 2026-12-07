using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class WPointerToNeedsToBeUsedOnRightNullabilityValidator
    : IValueMemberValidator {
  public static readonly Rule
      WPOINTER_TO_CAN_ONLY_BE_USED_ON_NON_NULLABLE_RULE
          = new(
              $"{nameof(WPointerToAttribute)} can only be used on non-nullables",
              $"Member '{{0}}' points to a nullable member, so {nameof(WPointerToOrNullAttribute)} should be used instead.");

  public static readonly Rule
      WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_NULLABLE_RULE
          = new(
              $"{nameof(WPointerToOrNullAttribute)} can only be used on nullables",
              $"Member '{{0}}' points to a non-nullable member, so {nameof(WPointerToAttribute)} should be used instead.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember) {
    if (typeInfo?.Kind != SchemaTypeKind.INTEGER) {
      return;
    }

    if (memberSymbol.GetBoundAttribute<WPointerToAttribute,
            IPointerToAttribute>() is { } wPointerTo &&
        wPointerTo.AccessChainToOtherMember.Target.IsNullable) {
      memberSymbol.Report(WPOINTER_TO_CAN_ONLY_BE_USED_ON_NON_NULLABLE_RULE);
    }

    if (memberSymbol.GetBoundAttribute<WPointerToOrNullAttribute,
            IPointerToAttribute>() is { } wPointerToOrNull &&
        !wPointerToOrNull.AccessChainToOtherMember.Target.IsNullable) {
      memberSymbol.Report(WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_NULLABLE_RULE);
    }
  }
}