using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.text;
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
              $"{nameof(PointersToElementsAttribute)} cannot be combined with {nameof(UntilPredicateAttribute)}",
              $"Member '{{0}}' cannot combine {nameof(PointersToElementsAttribute)} or {nameof(RPointersToElementsAttribute)} with {nameof(UntilPredicateAttribute)}.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_UNTIL_INCLUDE_TERMINATOR_NOT_SUPPORTED_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} with {nameof(UntilSentinelAttribute)} cannot set IncludeTerminator = true",
              $"Member '{{0}}' uses {nameof(PointersToElementsAttribute)} with {nameof(UntilSentinelAttribute)}, which does not support IncludeTerminator = true.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_NULL_EQUALS_SENTINEL_RULE
          = new(
              $"{nameof(PointersToElementsOrNullAttribute)} nullValue cannot equal sentinel",
              $"Member '{{0}}' uses the same value for pointer nullValue and [{nameof(UntilSentinelAttribute)}], making null elements indistinguishable from the table terminator.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_CANNOT_COMBINE_WITH_SCOPED_TO_NEXT_OFFSET_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} cannot be combined with {nameof(RScopedToNextOffsetAttribute)}",
              $"Member '{{0}}' cannot combine pointers-to-elements attributes with [{nameof(RScopedToNextOffsetAttribute)}].");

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

    if (memberSymbol.HasAttribute<RScopedToNextOffsetAttribute>()) {
      memberSymbol.Report(
          POINTERS_TO_ELEMENTS_CANNOT_COMBINE_WITH_SCOPED_TO_NEXT_OFFSET_RULE);
    }

    if (memberSymbol.HasAttribute<UntilPredicateAttribute>()) {
      memberSymbol.Report(POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_RULE);
    }

    if (memberSymbol.GetAttribute<UntilSentinelAttribute>() is { } untilSentinelAttr) {
      if (untilSentinelAttr.IncludeTerminator) {
        memberSymbol.Report(
            POINTERS_TO_ELEMENTS_UNTIL_INCLUDE_TERMINATOR_NOT_SUPPORTED_RULE);
      }

      if (sequenceMemberType.PointersToElements?.NullValue is { } nullVal) {
        var ptrMemberType = new IntegerMemberType(
            sequenceMemberType.PointersToElements.PointerType.AsPrimitiveType(),
            false, false, false, default, "", false, default, default, null, null);
        if (UntilHelper.TryFormatSentinelLiteral(
                untilSentinelAttr.SentinelValue,
                ptrMemberType,
                out var sentLit,
                out _) &&
            UntilHelper.TryFormatSentinelLiteral(
                nullVal,
                ptrMemberType,
                out var nullLit,
                out _) &&
            sentLit == nullLit) {
          memberSymbol.Report(POINTERS_TO_ELEMENTS_NULL_EQUALS_SENTINEL_RULE);
        }
      }
    }

    if (sequenceMemberType.PointersToElements?.NullValue != null &&
        !sequenceMemberType.ElementType.IsNullable) {
      memberSymbol.Report(
          POINTERS_TO_ELEMENTS_NULL_VALUE_REQUIRES_NULLABLE_ELEMENT_RULE);
    }
  }
}

