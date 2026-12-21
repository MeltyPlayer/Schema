using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class SequenceAttributesCanOnlyBeUsedOnSequencesValidator : IValueMemberValidator {
  public static readonly Rule SEQUENCE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
      = new(
          $"{nameof(ElementCountAttribute)} can only be used on sequences",
          $"Member '{{0}}' is not a sequence, so it cannot have an {nameof(ElementCountAttribute)}.");

  public static readonly Rule RSEQUENCE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
      = new(
          $"{nameof(RElementCountAttribute)} can only be used on sequences",
          $"Member '{{0}}' is not a sequence, so it cannot have an {nameof(RElementCountAttribute)}.");

  public static readonly Rule RUNTIL_EOF_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
      = new(
          $"{nameof(RUntilEofAttribute)} can only be used on sequences",
          $"Member '{{0}}' is not a sequence, so it cannot have an {nameof(RUntilEofAttribute)}.");

  public static readonly Rule UNTIL_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
      = new(
          $"{nameof(UntilSentinelAttribute)}/{nameof(UntilPredicateAttribute)} can only be used on sequences",
          $"Member '{{0}}' is not a sequence, so it cannot have an {nameof(UntilSentinelAttribute)} or {nameof(UntilPredicateAttribute)}.");

  public static readonly Rule BYTE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
      = new(
          $"{nameof(SequenceByteCountAttribute)} can only be used on sequences",
          $"Member '{{0}}' is not a sequence, so it cannot have a {nameof(SequenceByteCountAttribute)}.");

  public static readonly Rule RBYTE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
      = new(
          $"{nameof(RSequenceByteCountAttribute)} can only be used on sequences",
          $"Member '{{0}}' is not a sequence, so it cannot have an {nameof(RSequenceByteCountAttribute)}.");

  public static readonly Rule UNSUPPORTED_SEQUENCE_TYPE_FOR_LENGTH_RULE
      = new(
          "Sequence type does not support length/until-EOF attribute",
          "Member '{0}' uses a read-only or incompatible sequence type for the specified length or [RUntilEof] attribute.");

  public static readonly Rule INNER_SEQUENCE_ATTRIBUTE_REQUIRES_JAGGED_SEQUENCE_RULE
      = new(
          $"{nameof(InnerRElementCountAttribute)}/{nameof(InnerRSequenceByteCountAttribute)} require a jagged sequence",
          $"Member '{{0}}' is not a jagged sequence of sequences, so it cannot use {nameof(InnerRElementCountAttribute)} or {nameof(InnerRSequenceByteCountAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var hasInnerSeqAttr =
        memberSymbol.HasAttribute<InnerRElementCountAttribute>() ||
        memberSymbol.HasAttribute<InnerRSequenceByteCountAttribute>();
    if (hasInnerSeqAttr &&
        typeInfo is not ISequenceTypeInfo { ElementTypeInfo: ISequenceTypeInfo }) {
      memberSymbol.Report(INNER_SEQUENCE_ATTRIBUTE_REQUIRES_JAGGED_SEQUENCE_RULE);
    }
    if (typeInfo is ISequenceTypeInfo seqInfo) {
      var hasLengthAttr =
          memberSymbol.HasAttribute<ElementCountAttribute>() ||
          memberSymbol.HasAttribute<RElementCountAttribute>() ||
          memberSymbol.HasAttribute<SequenceByteCountAttribute>() ||
          memberSymbol.HasAttribute<RSequenceByteCountAttribute>();
      var hasUntilEof = memberSymbol.HasAttribute<RUntilEofAttribute>();

      if (!seqInfo.IsLengthConst &&
          seqInfo.SequenceType == SequenceType.READ_ONLY_LIST &&
          (hasLengthAttr || hasUntilEof)) {
        memberSymbol.Report(UNSUPPORTED_SEQUENCE_TYPE_FOR_LENGTH_RULE);
      } else if (hasUntilEof &&
                 (seqInfo.SequenceType == SequenceType.READ_ONLY_LIST ||
                  seqInfo.SequenceType.IsISequence())) {
        memberSymbol.Report(UNSUPPORTED_SEQUENCE_TYPE_FOR_LENGTH_RULE);
      }
      return;
    }

    if (typeInfo?.Kind == SchemaTypeKind.SEQUENCE) {
      return;
    }

    if (memberSymbol.HasAttribute<ElementCountAttribute>()) {
      memberSymbol.Report(SEQUENCE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE);
    }
    if (memberSymbol.HasAttribute<RElementCountAttribute>()) {
      memberSymbol.Report(RSEQUENCE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE);
    }
    if (memberSymbol.HasAttribute<RUntilEofAttribute>()) {
      memberSymbol.Report(RUNTIL_EOF_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE);
    }
    if (memberSymbol.HasAttribute<UntilSentinelAttribute>() ||
        memberSymbol.HasAttribute<UntilPredicateAttribute>()) {
      memberSymbol.Report(UNTIL_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE);
    }
    if (memberSymbol.HasAttribute<SequenceByteCountAttribute>()) {
      memberSymbol.Report(BYTE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE);
    }
    if (memberSymbol.HasAttribute<RSequenceByteCountAttribute>()) {
      memberSymbol.Report(RBYTE_LENGTH_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE);
    }
  }
}