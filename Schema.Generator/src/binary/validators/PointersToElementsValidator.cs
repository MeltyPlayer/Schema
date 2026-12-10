using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class PointersToElementsValidator : IValueMemberValidator {
  public static readonly Rule
      POINTERS_TO_ELEMENTS_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} can only be used on sequences",
              $"Member '{{0}}' is not a sequence, so it cannot have {nameof(PointersToElementsAttribute)} or {nameof(RPointersToElementsAttribute)}.");

  public static readonly Rule
      CANNOT_HAVE_BOTH_POINTERS_TO_ELEMENTS_ATTRIBUTES_RULE
          = new(
              $"Member cannot have both {nameof(PointersToElementsAttribute)} and {nameof(RPointersToElementsAttribute)}",
              $"Member '{{0}}' cannot have both {nameof(PointersToElementsAttribute)} and {nameof(RPointersToElementsAttribute)}.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_NOT_SUPPORTED_ON_ISEQUENCE_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} is not supported on ISequence types",
              $"Member '{{0}}' is an ISequence type, which is not supported with {nameof(PointersToElementsAttribute)} or {nameof(RPointersToElementsAttribute)}.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_END_OF_STREAM_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} cannot be combined with {nameof(RSequenceUntilEndOfStreamAttribute)}",
              $"Member '{{0}}' cannot combine {nameof(PointersToElementsAttribute)} or {nameof(RPointersToElementsAttribute)} with {nameof(RSequenceUntilEndOfStreamAttribute)}.");

  public static readonly Rule
      POINTERS_TO_ELEMENTS_NULL_VALUE_REQUIRES_NULLABLE_ELEMENT_RULE
          = new(
              $"{nameof(PointersToElementsAttribute)} nullValue requires a nullable element type",
              $"Member '{{0}}' specifies a pointer nullValue, so its sequence elements must be nullable.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember) {
    var hasReadWrite = memberSymbol.HasAttribute<PointersToElementsAttribute>();
    var hasReadOnly = memberSymbol.HasAttribute<RPointersToElementsAttribute>();
    if (!hasReadWrite && !hasReadOnly) {
      return;
    }

    if (hasReadWrite && hasReadOnly) {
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

    if (sequenceMemberType.LengthSourceType ==
        SequenceLengthSourceType.UNTIL_END_OF_STREAM) {
      memberSymbol.Report(
          POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_END_OF_STREAM_RULE);
    }

    if (sequenceMemberType.PointersToElements?.NullValue != null &&
        !sequenceMemberType.ElementType.IsNullable) {
      memberSymbol.Report(
          POINTERS_TO_ELEMENTS_NULL_VALUE_REQUIRES_NULLABLE_ELEMENT_RULE);
    }
  }
}

