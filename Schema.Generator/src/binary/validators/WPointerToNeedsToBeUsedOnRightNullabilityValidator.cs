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

  public static readonly Rule
      NULL_WHEN_EMPTY_REQUIRES_COLLECTION_OR_STRING_RULE
          = new(
              "NullWhenEmpty requires a sequence or string target",
              $"Member '{{0}}' specifies NullWhenEmpty = true, which is only supported when targeting a sequence or string.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var isParallelSeq =
        typeInfo is ISequenceTypeInfo &&
        boundAttributes.GetPointerTo()?.TargetIsSequence == true;
    if (typeInfo?.Kind != SchemaTypeKind.INTEGER && !isParallelSeq) {
      return;
    }

    if (boundAttributes.GetPointerTo() is { } pointerTo) {
      var targetNullable = isParallelSeq
          ? pointerTo.TargetElementIsNullable
          : pointerTo.AccessChainToOtherMember.Target.IsNullable;
      if (memberSymbol.HasAttribute<WPointerToAttribute>() && targetNullable) {
        memberSymbol.Report(WPOINTER_TO_CAN_ONLY_BE_USED_ON_NON_NULLABLE_RULE);
      }

      if (pointerTo.NullWhenEmpty &&
          !(isParallelSeq
              ? pointerTo.TargetElementIsSequenceOrString
              : pointerTo.TargetIsSequence || pointerTo.TargetIsString)) {
        memberSymbol.Report(NULL_WHEN_EMPTY_REQUIRES_COLLECTION_OR_STRING_RULE);
      }

      var hasNullCondition =
          pointerTo.NullWhenEmpty ||
          pointerTo.NullWhenChain != null ||
          pointerTo.NullIfNotChain != null ||
          pointerTo.HasInvalidNullWhen ||
          pointerTo.HasInvalidNullIfNot;
      if (memberSymbol.HasAttribute<WPointerToOrNullAttribute>() &&
          !targetNullable &&
          !hasNullCondition) {
        memberSymbol.Report(WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_NULLABLE_RULE);
      }
    }
  }
}