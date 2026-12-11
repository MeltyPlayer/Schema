using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RequiredSequenceAttributeValidator
    : IValueMemberValidator {
  public static readonly Rule SEQUENCE_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE
      = new(
          $"Sequences can only have one of {nameof(SequenceLengthAttribute)}, {nameof(RSequenceLengthAttribute)}, {nameof(RUntilEofAttribute)}, or {nameof(UntilAttribute)}",
          $"Sequence member '{{0}}' can only have one of {nameof(SequenceLengthAttribute)}, {nameof(RSequenceLengthAttribute)}, {nameof(RUntilEofAttribute)}, and {nameof(UntilAttribute)}.");

  public static readonly Rule SEQUENCE_REQUIRES_ATTRIBUTE_RULE
      = new(
          $"Sequences need a {nameof(SequenceLengthAttribute)}, {nameof(RSequenceLengthAttribute)}, {nameof(RUntilEofAttribute)}, or {nameof(UntilAttribute)}",
          $"Sequence member '{{0}}' must have a {nameof(SequenceLengthAttribute)}, {nameof(RSequenceLengthAttribute)}, {nameof(RUntilEofAttribute)}, or {nameof(UntilAttribute)}.");

  public static readonly Rule CONST_LENGTH_SEQUENCE_CANNOT_HAVE_LENGTH_ATTRIBUTE_RULE
      = new(
          $"Const-length sequences cannot have a {nameof(SequenceLengthAttribute)}, {nameof(RSequenceLengthAttribute)}, or {nameof(RUntilEofAttribute)}",
          $"Sequence member '{{0}}' has a const-length, so it cannot have a {nameof(SequenceLengthAttribute)}, {nameof(RSequenceLengthAttribute)}, or {nameof(RUntilEofAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo?.Kind != SchemaTypeKind.SEQUENCE) {
      return;
    }

    var attributeCount
        = (memberSymbol.HasAttribute<SequenceLengthAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RSequenceLengthAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RUntilEofAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<UntilAttribute>() ? 1 : 0);
    if (typeInfo is ISequenceTypeInfo { IsLengthConst: true }) {
      var constConflictCount =
          attributeCount - (memberSymbol.HasAttribute<UntilAttribute>() ? 1 : 0);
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