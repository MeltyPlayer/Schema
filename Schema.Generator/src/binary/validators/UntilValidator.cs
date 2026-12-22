using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class UntilValidator : IValueMemberValidator {
  public static readonly Rule
      UNTIL_NOT_SUPPORTED_ON_READONLY_SEQUENCE_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)}/{nameof(UntilPredicateAttribute)} cannot be used on fixed-size or read-only sequence",
              $"Member '{{0}}' has a fixed-size or read-only sequence type, which cannot be resized for [{nameof(UntilSentinelAttribute)}] or [{nameof(UntilPredicateAttribute)}]. Use an array or List<T> with a setter or mutable list instead.");

  public static readonly Rule
      UNTIL_NOT_SUPPORTED_ON_ISEQUENCE_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)}/{nameof(UntilPredicateAttribute)} is not supported on ISchemaSequence types",
              $"Member '{{0}}' is an ISchemaSequence type, which is not supported with [{nameof(UntilSentinelAttribute)}] or [{nameof(UntilPredicateAttribute)}].");

  public static readonly Rule
      UNTIL_PREDICATE_NOT_FOUND_RULE
          = new(
              $"{nameof(UntilPredicateAttribute)} method not found",
              $"Member '{{0}}' specifies an [{nameof(UntilPredicateAttribute)}] method that was not found on the containing type.");

  public static readonly Rule
      UNTIL_PREDICATE_INVALID_SIGNATURE_RULE
          = new(
              $"{nameof(UntilPredicateAttribute)} method has invalid signature",
              $"Member '{{0}}' specifies an [{nameof(UntilPredicateAttribute)}] method that must take one element parameter and return bool.");

  public static readonly Rule
      UNTIL_PREDICATE_REQUIRES_TERMINATOR_FOR_WRITE_RULE
          = new(
              $"{nameof(UntilPredicateAttribute)} requires Terminator on IBinaryConvertible",
              $"Member '{{0}}' uses [{nameof(UntilPredicateAttribute)}] on an IBinaryConvertible type with IncludeTerminator = false, so Terminator = nameof(...) must be specified for writing.");

  public static readonly Rule
      UNTIL_TERMINATOR_NOT_ALLOWED_WITH_INCLUDE_TERMINATOR_RULE
          = new(
              $"{nameof(UntilPredicateAttribute)}.Terminator cannot be used with IncludeTerminator = true",
              $"Member '{{0}}' sets both Terminator and IncludeTerminator = true on [{nameof(UntilPredicateAttribute)}]; remove Terminator because the terminator is already included as the last element.");

  public static readonly Rule
      UNTIL_TERMINATOR_INVALID_RULE
          = new(
              $"{nameof(UntilPredicateAttribute)}.Terminator member not found or incompatible type",
              $"Member '{{0}}' specifies an [{nameof(UntilPredicateAttribute)}].Terminator member that does not exist or does not return a compatible element type.");

  public static readonly Rule
      UNTIL_SENTINEL_UNSUPPORTED_ELEMENT_TYPE_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)} requires primitive or enum element type",
              $"Member '{{0}}' uses [{nameof(UntilSentinelAttribute)}] on a non-primitive element type; use [{nameof(UntilPredicateAttribute)}(nameof(...))] instead.");

  public static readonly Rule
      UNTIL_SENTINEL_INVALID_VALUE_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)} value is incompatible with element type",
              $"Member '{{0}}' has an [{nameof(UntilSentinelAttribute)}] value whose type is incompatible with the sequence element type.");

  public static readonly Rule
      UNTIL_SENTINEL_OUT_OF_RANGE_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)} value is out of range for element type",
              $"Member '{{0}}' has an [{nameof(UntilSentinelAttribute)}] value that overflows the range of the sequence element type.");

  public static readonly Rule
      UNTIL_FIRST_MEMBER_ONLY_INCLUDE_TERMINATOR_CONFLICT_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)}.{nameof(UntilSentinelAttribute.FirstMemberOnly)} cannot combine with {nameof(UntilSentinelAttribute.IncludeTerminator)}",
              $"Member '{{0}}' cannot set {nameof(UntilSentinelAttribute.FirstMemberOnly)} = true together with {nameof(UntilSentinelAttribute.IncludeTerminator)} = true.");

  public static readonly Rule
      UNTIL_FIRST_MEMBER_ONLY_INVALID_CONTEXT_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)}.{nameof(UntilSentinelAttribute.FirstMemberOnly)} cannot combine with switch/pointer/next-offset/length attributes",
              $"Member '{{0}}' sets {nameof(UntilSentinelAttribute.FirstMemberOnly)} = true, which cannot combine with [{nameof(SwitchOnElementsAttribute)}], [{nameof(RPointersToElementsAttribute)}], [{nameof(RNextOffsetAttribute)}], [{nameof(RScopedToNextOffsetAttribute)}], or other length attributes.");

  public static readonly Rule
      UNTIL_FIRST_MEMBER_ONLY_INCOMPATIBLE_ELEMENT_RULE
          = new(
              $"{nameof(UntilSentinelAttribute)}.{nameof(UntilSentinelAttribute.FirstMemberOnly)} requires compatible [{nameof(BinarySchemaAttribute)}] element",
              $"Member '{{0}}' sets {nameof(UntilSentinelAttribute.FirstMemberOnly)} = true, which requires a [{nameof(BinarySchemaAttribute)}] element whose first serialized member is an unconditional non-nullable primitive, enum, or fixed/delimited string.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var untilPredicateAttribute =
        memberSymbol.GetAttribute<UntilPredicateAttribute>();
    var untilSentinelAttribute =
        memberSymbol.GetAttribute<UntilSentinelAttribute>();
    if (untilPredicateAttribute == null && untilSentinelAttribute == null) {
      return;
    }

    if (typeInfo is not ISequenceTypeInfo sequenceTypeInfo ||
        valueMember.MemberType is not ISequenceMemberType sequenceMemberType) {
      return;
    }

    if (sequenceMemberType.IsLengthConst ||
        sequenceMemberType.SequenceType is SequenceType.READ_ONLY_LIST
            or SequenceType.READ_ONLY_SEQUENCE) {
      memberSymbol.Report(UNTIL_NOT_SUPPORTED_ON_READONLY_SEQUENCE_RULE);
    }

    if (sequenceMemberType.SequenceType.IsISequence()) {
      memberSymbol.Report(UNTIL_NOT_SUPPORTED_ON_ISEQUENCE_RULE);
    }

    var containerTypeSymbol = memberSymbol.Symbol.ContainingType;
    var elementTypeSymbol = sequenceTypeInfo.ElementTypeInfo.TypeSymbol;

    if (untilPredicateAttribute != null) {
      if (!UntilHelper.TryResolvePredicate(
              containerTypeSymbol,
              elementTypeSymbol,
              untilPredicateAttribute.PredicateName ?? "",
              out _,
              out _,
              out var predicateStatus)) {
        switch (predicateStatus) {
          case UntilHelper.PredicateResolveStatus.NOT_FOUND:
            memberSymbol.Report(UNTIL_PREDICATE_NOT_FOUND_RULE);
            break;
          default:
            memberSymbol.Report(UNTIL_PREDICATE_INVALID_SIGNATURE_RULE);
            break;
        }
      }

      if (!string.IsNullOrEmpty(untilPredicateAttribute.Terminator)) {
        if (untilPredicateAttribute.IncludeTerminator) {
          memberSymbol.Report(
              UNTIL_TERMINATOR_NOT_ALLOWED_WITH_INCLUDE_TERMINATOR_RULE);
        } else if (!UntilHelper.TryResolveTerminator(
                       containerTypeSymbol,
                       elementTypeSymbol,
                       untilPredicateAttribute.Terminator!,
                       out _,
                       out _,
                       out _)) {
          memberSymbol.Report(UNTIL_TERMINATOR_INVALID_RULE);
        }
      } else {
        var needsWrite =
            containerTypeSymbol.Implements<IBinarySerializable>() &&
            containerTypeSymbol.MemberNames.All(m => m != "Write");
        if (needsWrite && !untilPredicateAttribute.IncludeTerminator) {
          memberSymbol.Report(UNTIL_PREDICATE_REQUIRES_TERMINATOR_FOR_WRITE_RULE);
        }
      }

      return;
    }

    var sentinelTargetType = sequenceMemberType.PointersToElements is { } ptrsModel
        ? new IntegerMemberType(
            ptrsModel.PointerType.AsPrimitiveType(),
            false, false, false, default, "", false, default, default, null, null)
        : sequenceMemberType.ElementType;

    if (untilSentinelAttribute!.FirstMemberOnly) {
      var untilModel = sequenceMemberType.Until;
      if (untilSentinelAttribute.IncludeTerminator ||
          untilModel is {
              FirstMemberStatus: FirstMemberOnlyStatus.INCLUDE_TERMINATOR_CONFLICT
          }) {
        memberSymbol.Report(
            UNTIL_FIRST_MEMBER_ONLY_INCLUDE_TERMINATOR_CONFLICT_RULE);
        return;
      }

      if (untilModel is { FirstMemberStatus: FirstMemberOnlyStatus.INVALID_CONTEXT } ||
          sequenceMemberType.PointersToElements != null ||
          sequenceMemberType.SwitchOnElements != null ||
          sequenceMemberType.NextOffset != null ||
          sequenceMemberType.ScopedToNextOffset != null) {
        memberSymbol.Report(UNTIL_FIRST_MEMBER_ONLY_INVALID_CONTEXT_RULE);
        return;
      }

      if (untilModel?.FirstMemberType == null ||
          untilModel.FirstMemberStatus != FirstMemberOnlyStatus.OK) {
        memberSymbol.Report(UNTIL_FIRST_MEMBER_ONLY_INCOMPATIBLE_ELEMENT_RULE);
        return;
      }

      sentinelTargetType = untilModel.FirstMemberType;
    }

    if (!UntilHelper.TryFormatSentinelLiteral(
            untilSentinelAttribute.SentinelValue,
            sentinelTargetType,
            out _,
            out var sentinelStatus)) {
      switch (sentinelStatus) {
        case UntilHelper.SentinelParseStatus.UNSUPPORTED_ELEMENT_TYPE:
          memberSymbol.Report(UNTIL_SENTINEL_UNSUPPORTED_ELEMENT_TYPE_RULE);
          break;
        case UntilHelper.SentinelParseStatus.OUT_OF_RANGE:
          memberSymbol.Report(UNTIL_SENTINEL_OUT_OF_RANGE_RULE);
          break;
        default:
          memberSymbol.Report(UNTIL_SENTINEL_INVALID_VALUE_RULE);
          break;
      }
    }
  }
}
