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

  public static readonly Rule INVALID_DYNAMIC_SEQUENCE_WIDTH_RULE
      = new(
          $"Invalid runtime width member for {nameof(ElementCountAttribute)}",
          $"Sequence member '{{0}}' specifies a width member on {nameof(ElementCountAttribute)} that was not found, appears later, or does not have type {nameof(IntegerType)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (valueMember.IsChunkMember ||
        valueMember.MemberType is IConverterMemberType) {
      return;
    }

    if (valueMember.MemberType is ISequenceMemberType { HasInvalidLengthWidth: true }) {
      memberSymbol.Report(INVALID_DYNAMIC_SEQUENCE_WIDTH_RULE);
    }

    if (typeInfo?.Kind != SchemaTypeKind.SEQUENCE) {
      return;
    }

    var hasInlineSwitchEndTag =
        (valueMember.MemberType as ISequenceMemberType)?.SwitchOnElements?.EndTagLiteral != null ||
        (valueMember.MemberType as ISequenceMemberType)?.SwitchOnElements?.HasInvalidEndTag == true;
    var untilCount
        = (memberSymbol.HasAttribute<UntilSentinelAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<UntilPredicateAttribute>() ? 1 : 0);
    var attributeCount
        = (memberSymbol.HasAttribute<ElementCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RElementCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<SequenceByteCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RSequenceByteCountAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<RUntilEofAttribute>() ? 1 : 0) +
          (hasInlineSwitchEndTag ? 1 : 0) +
          untilCount;
    var hasNextOffset = memberSymbol.HasAttribute<RNextOffsetAttribute>();
    var hasDerivedOuterCount =
        valueMember.Offset is { OffsetMemberIsSequence: true } ||
        valueMember.MemberType is ISequenceMemberType {
            ElementType: ISequenceMemberType {
                LengthSourceType: SequenceCountType.OtherMember,
                LengthMember: { IsSequence: true }
            }
        } ||
        valueMember.MemberType is ISequenceMemberType {
            ElementType: IStringType {
                LengthSourceType: StringCountType.OtherMember,
                LengthMember: { IsSequence: true }
            }
        };
    if (typeInfo is ISequenceTypeInfo { IsLengthConst: true }) {
      var constConflictCount = attributeCount - untilCount;
      if (constConflictCount >= 1) {
        memberSymbol.Report(CONST_LENGTH_SEQUENCE_CANNOT_HAVE_LENGTH_ATTRIBUTE_RULE);
      }
    } else {
      if (attributeCount > 1) {
        memberSymbol.Report(SEQUENCE_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE);
      } else if (attributeCount == 0 && !hasDerivedOuterCount && !hasNextOffset) {
        memberSymbol.Report(SEQUENCE_REQUIRES_ATTRIBUTE_RULE);
      }
    }
  }
}