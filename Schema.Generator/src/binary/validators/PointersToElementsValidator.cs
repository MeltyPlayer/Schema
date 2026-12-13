using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class PointersToElementsValidator : IValueMemberValidator {
  public static readonly Rule
      POINTERS_TO_ELEMENTS_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} can only be used on sequences",
              $"Member '{{0}}' is not a sequence, so it cannot have a pointers-to-elements attribute.");

  public static readonly Rule
      CANNOT_HAVE_BOTH_POINTERS_TO_ELEMENTS_ATTRIBUTES_RULE
          = new(
              $"Member can only have one pointers-to-elements attribute",
              $"Member '{{0}}' can only have one pointers-to-elements attribute.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_NOT_SUPPORTED_ON_ISEQUENCE_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} is not supported on ISchemaSequence types",
              $"Member '{{0}}' is an ISchemaSequence type, which is not supported with pointers-to-elements attributes.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_END_OF_STREAM_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} cannot be combined with {nameof(RUntilEofAttribute)}",
              $"Member '{{0}}' cannot combine {nameof(PointersToElementsAttribute)} or {nameof(RPointersToElementsAttribute)} with {nameof(RUntilEofAttribute)}.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} cannot be combined with {nameof(UntilSentinelAttribute)} or {nameof(UntilPredicateAttribute)}",
              $"Member '{{0}}' cannot combine {nameof(PointersToElementsAttribute)} or {nameof(RPointersToElementsAttribute)} with {nameof(UntilSentinelAttribute)} or {nameof(UntilPredicateAttribute)}.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_NULL_VALUE_REQUIRES_NULLABLE_ELEMENT_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} nullValue requires a nullable element type",
              $"Member '{{0}}' specifies a pointer nullValue, so its sequence elements must be nullable.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_NESTED_SEQUENCE_NOT_SUPPORTED_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} is not supported on nested or multi-dimensional arrays",
              $"Member '{{0}}' uses pointers-to-elements on a jagged or multi-dimensional array, which is not supported.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var attributeCount =
        (memberSymbol.HasAttribute<PointersToElementsAttribute>() ? 1 : 0) +
        (memberSymbol.HasAttribute<PointersToElementsOrNullAttribute>() ? 1 : 0) +
        (memberSymbol.HasAttribute<RPointersToElementsAttribute>() ? 1 : 0) +
        (memberSymbol.HasAttribute<RPointersToElementsOrNullAttribute>() ? 1 : 0);
    if (attributeCount == 0) {
      return;
    }

    if (attributeCount > 1) {
      memberSymbol.Report(CANNOT_HAVE_BOTH_POINTERS_TO_ELEMENTS_ATTRIBUTES_RULE);
      return;
    }

    if (typeInfo?.Kind != SchemaTypeKind.SEQUENCE ||
        valueMember.MemberType is not ISequenceMemberType sequenceMemberType) {
      memberSymbol.Report(POINTERS_TO_ELEMENTS_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE);
      return;
    }

    if (sequenceMemberType.SequenceType.IsISequence()) {
      memberSymbol.Report(POINTERS_TO_ELEMENTS_NOT_SUPPORTED_ON_ISEQUENCE_RULE);
    }

    if (sequenceMemberType.ElementType is ISequenceMemberType ||
        typeInfo is ISequenceTypeInfo { ArrayRank: > 1 }) {
      memberSymbol.Report(
          POINTERS_TO_ELEMENTS_NESTED_SEQUENCE_NOT_SUPPORTED_RULE);
    }

    if (sequenceMemberType.LengthSourceType ==
        SequenceCountType.UntilEndOfStream) {
      memberSymbol.Report(
          POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_END_OF_STREAM_RULE);
    }

    if (sequenceMemberType.LengthSourceType ==
        SequenceCountType.UntilSentinel ||
        memberSymbol.HasAttribute<UntilSentinelAttribute>() ||
        memberSymbol.HasAttribute<UntilPredicateAttribute>()) {
      memberSymbol.Report(POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_RULE);
    }

    if (sequenceMemberType.PointersToElements?.NullValue != null &&
        !sequenceMemberType.ElementType.IsNullable) {
      memberSymbol.Report(
          POINTERS_TO_ELEMENTS_NULL_VALUE_REQUIRES_NULLABLE_ELEMENT_RULE);
    }
  }
}

