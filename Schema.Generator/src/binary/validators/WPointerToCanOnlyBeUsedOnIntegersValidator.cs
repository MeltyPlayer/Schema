using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class WPointerToCanOnlyBeUsedOnIntegersValidator
    : IValueMemberValidator {
  public static readonly Rule WPOINTER_TO_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
      = new(
          $"{nameof(WPointerToAttribute)} can only be used on integers",
          $"Member '{{0}}' is not an integer, so it cannot have a {nameof(WPointerToAttribute)}.");

  public static readonly Rule WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
      = new(
          $"{nameof(WPointerToOrNullAttribute)} can only be used on integers",
          $"Member '{{0}}' is not a non-nullable supported integer, so it cannot have a {nameof(WPointerToOrNullAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo is IIntegerTypeInfo {
            IntegerType: not SchemaIntegerType.Undefined,
            IsNullable: false
        }) {
      return;
    }

    if (memberSymbol.HasAttribute<WPointerToAttribute>()) {
      memberSymbol.Report(WPOINTER_TO_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }

    if (memberSymbol.HasAttribute<WPointerToOrNullAttribute>()) {
      memberSymbol.Report(WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
  }
}