using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator : IValueMemberValidator {
  public static readonly Rule
      WLENGTH_OF_SEQUENCE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WLengthOfSequenceAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WLengthOfSequenceAttribute)}.");
  
  public static readonly Rule
      WLENGTH_OF_STRING_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WLengthOfStringAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WLengthOfStringAttribute)}.");

  public static readonly Rule
      WSIZE_OF_MEMBER_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WSizeOfMemberAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WSizeOfMemberAttribute)}.");
  
  public static readonly Rule
      WSIZE_OF_STREAM_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WSizeOfStreamAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WSizeOfStreamAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo?.Kind == SchemaTypeKind.INTEGER) {
      return;
    }

    if (memberSymbol.HasAttribute<WLengthOfSequenceAttribute>()) {
      memberSymbol.Report(WLENGTH_OF_SEQUENCE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
    if (memberSymbol.HasAttribute<WLengthOfStringAttribute>()) {
      memberSymbol.Report(WLENGTH_OF_STRING_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
    if (memberSymbol.HasAttribute<WSizeOfMemberAttribute>()) {
      memberSymbol.Report(WSIZE_OF_MEMBER_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
    if (memberSymbol.HasAttribute<WSizeOfStreamAttribute>()) {
      memberSymbol.Report(WSIZE_OF_STREAM_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
  }
}