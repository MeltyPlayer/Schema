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

  public static readonly Rule WPOINTER_TO_KEYED_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
      = new(
          "Keyed write pointer attribute can only be used on integers",
          "Member '{0}' is not a non-nullable supported integer, so it cannot have [WPointerToLabel*] or [WPointerToDeferred*].");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo is IIntegerTypeInfo {
            IntegerType: not IntegerType.Undefined,
            IsNullable: false
        }) {
      return;
    }

    if (typeInfo is ISequenceTypeInfo {
            ArrayRank: 1,
            IsNullable: false,
            SequenceType: SequenceType.MUTABLE_ARRAY
                       or SequenceType.IMMUTABLE_ARRAY
                       or SequenceType.MUTABLE_LIST
                       or SequenceType.READ_ONLY_LIST
                       or SequenceType.MEMORY
                       or SequenceType.READ_ONLY_MEMORY,
            ElementTypeInfo: IIntegerTypeInfo {
                IntegerType: not IntegerType.Undefined,
                IsNullable: false
            }
        } &&
        boundAttributes.GetPointerTo()?.TargetIsSequence == true) {
      return;
    }

    if (memberSymbol.HasAttribute<WPointerToAttribute>()) {
      memberSymbol.Report(WPOINTER_TO_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }

    if (memberSymbol.HasAttribute<WPointerToOrNullAttribute>()) {
      memberSymbol.Report(WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }

    if (memberSymbol.HasAttribute<WPointerToLabelAttribute>() ||
        memberSymbol.HasAttribute<WPointerToLabelOrNullAttribute>() ||
        memberSymbol.HasAttribute<WPointerToDeferredAttribute>() ||
        memberSymbol.HasAttribute<WPointerToDeferredOrNullAttribute>()) {
      memberSymbol.Report(WPOINTER_TO_KEYED_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
  }
}