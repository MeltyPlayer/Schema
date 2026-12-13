using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RequiredSequenceAttributeValidator
    : IValueMemberValidator {
  public static readonly Rule SEQUENCE_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE
      = new(
          $"Sequences can only have one of {nameof(ElementCountAttribute)}, {nameof(RElementCountAttribute)}, {nameof(RUntilEofAttribute)}, {nameof(UntilSentinelAttribute)}, or {nameof(UntilPredicateAttribute)}",
          $"Sequence member '{{0}}' can only have one of {nameof(ElementCountAttribute)}, {nameof(RElementCountAttribute)}, {nameof(RUntilEofAttribute)}, {nameof(UntilSentinelAttribute)}, and {nameof(UntilPredicateAttribute)}.");

  public static readonly Rule SEQUENCE_REQUIRES_ATTRIBUTE_RULE
      = new(
          $"Sequences need an {nameof(ElementCountAttribute)}, {nameof(RElementCountAttribute)}, {nameof(RUntilEofAttribute)}, {nameof(UntilSentinelAttribute)}, or {nameof(UntilPredicateAttribute)}",
          $"Sequence member '{{0}}' must have an {nameof(ElementCountAttribute)}, {nameof(RElementCountAttribute)}, {nameof(RUntilEofAttribute)}, {nameof(UntilSentinelAttribute)}, or {nameof(UntilPredicateAttribute)}.");

  public static readonly Rule CONST_LENGTH_SEQUENCE_CANNOT_HAVE_LENGTH_ATTRIBUTE_RULE
      = new(
          $"Const-length sequences cannot have an {nameof(ElementCountAttribute)}, {nameof(RElementCountAttribute)}, or {nameof(RUntilEofAttribute)}",
          $"Sequence member '{{0}}' has a const-length, so it cannot have an {nameof(ElementCountAttribute)}, {nameof(RElementCountAttribute)}, or {nameof(RUntilEofAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo?.Kind != SchemaTypeKind.SEQUENCE) {
      return;
    }

    var untilCount
        = (memberSymbol.HasAttribute<UntilSentinelAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<UntilPredicateAttribute>() ? 1 : 0);
    var attributeCount
        = (memberSymbol.HasAttribute<ElementCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RElementCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<SequenceByteCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RSequenceByteCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RUntilEofAttribute>() ? 1 : 0) +
          untilCount;
    if (typeInfo is ISequenceTypeInfo { IsLengthConst: true }) {
      var constConflictCount = attributeCount - untilCount;
      if (constConflictCount >= 1) {
        memberSymbol.Report(CONST_LENGTH_SEQUENCE_CANNOT_HAVE_LENGTH_ATTRIBUTE_RULE);
      }
    } else {
      if (attributeCount > 1) {
        memberSymbol.Report(SEQUENCE_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE);
      } else if (attributeCount == 0) {
        memberSymbol.Report(SEQUENCE_REQUIRES_ATTRIBUTE_RULE);
      }
    }
  }
}