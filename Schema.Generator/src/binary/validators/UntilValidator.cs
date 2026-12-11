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
              $"{nameof(UntilAttribute)} cannot be used on fixed-size or read-only sequence",
              $"Member '{{0}}' has a fixed-size or read-only sequence type, which cannot be resized for [{nameof(UntilAttribute)}]. Use an array or List<T> with a setter or mutable list instead.");

  public static readonly Rule
      UNTIL_NOT_SUPPORTED_ON_ISEQUENCE_RULE
          = new(
              $"{nameof(UntilAttribute)} is not supported on IElements types",
              $"Member '{{0}}' is an IElements type, which is not supported with [{nameof(UntilAttribute)}].");

  public static readonly Rule
      UNTIL_PREDICATE_NOT_FOUND_RULE
          = new(
              $"{nameof(UntilAttribute)} predicate method not found",
              $"Member '{{0}}' specifies an [{nameof(UntilAttribute)}] predicate method that was not found on the containing type.");

  public static readonly Rule
      UNTIL_PREDICATE_INVALID_SIGNATURE_RULE
          = new(
              $"{nameof(UntilAttribute)} predicate method has invalid signature",
              $"Member '{{0}}' specifies an [{nameof(UntilAttribute)}] predicate method that must take one element parameter and return bool.");

  public static readonly Rule
      UNTIL_PREDICATE_REQUIRES_TERMINATOR_FOR_WRITE_RULE
          = new(
              $"{nameof(UntilAttribute)} predicate requires Terminator on IBinaryConvertible",
              $"Member '{{0}}' uses predicate [{nameof(UntilAttribute)}] on an IBinaryConvertible type with IncludeTerminator = false, so Terminator = nameof(...) must be specified for writing.");

  public static readonly Rule
      UNTIL_TERMINATOR_NOT_ALLOWED_WITH_INCLUDE_TERMINATOR_RULE
          = new(
              $"{nameof(UntilAttribute)}.Terminator cannot be used with IncludeTerminator = true",
              $"Member '{{0}}' sets both Terminator and IncludeTerminator = true on [{nameof(UntilAttribute)}]; remove Terminator because the terminator is already included as the last element.");

  public static readonly Rule
      UNTIL_TERMINATOR_ONLY_VALID_FOR_PREDICATE_RULE
          = new(
              $"{nameof(UntilAttribute)}.Terminator is only valid for predicate mode",
              $"Member '{{0}}' sets Terminator on a constant-sentinel [{nameof(UntilAttribute)}]; Terminator is only used with predicate [{nameof(UntilAttribute)}].");

  public static readonly Rule
      UNTIL_TERMINATOR_INVALID_RULE
          = new(
              $"{nameof(UntilAttribute)}.Terminator member not found or incompatible type",
              $"Member '{{0}}' specifies an [{nameof(UntilAttribute)}].Terminator member that does not exist or does not return a compatible element type.");

  public static readonly Rule
      UNTIL_SENTINEL_UNSUPPORTED_ELEMENT_TYPE_RULE
          = new(
              $"{nameof(UntilAttribute)} constant sentinel requires primitive or enum element type",
              $"Member '{{0}}' uses a constant sentinel in [{nameof(UntilAttribute)}] on a non-primitive element type; use a predicate method [Until(nameof(...))] instead.");

  public static readonly Rule
      UNTIL_SENTINEL_INVALID_VALUE_RULE
          = new(
              $"{nameof(UntilAttribute)} sentinel value is incompatible with element type",
              $"Member '{{0}}' has an [{nameof(UntilAttribute)}] sentinel value whose type is incompatible with the sequence element type.");

  public static readonly Rule
      UNTIL_SENTINEL_OUT_OF_RANGE_RULE
          = new(
              $"{nameof(UntilAttribute)} sentinel value is out of range for element type",
              $"Member '{{0}}' has an [{nameof(UntilAttribute)}] sentinel value that overflows the range of the sequence element type.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var untilAttribute = memberSymbol.GetAttribute<UntilAttribute>();
    if (untilAttribute == null) {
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

    if (untilAttribute.HasPredicate) {
      if (!UntilHelper.TryResolvePredicate(
              containerTypeSymbol,
              elementTypeSymbol,
              untilAttribute.PredicateName ?? "",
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

      if (!string.IsNullOrEmpty(untilAttribute.Terminator)) {
        if (untilAttribute.IncludeTerminator) {
          memberSymbol.Report(
              UNTIL_TERMINATOR_NOT_ALLOWED_WITH_INCLUDE_TERMINATOR_RULE);
        } else if (!UntilHelper.TryResolveTerminator(
                       containerTypeSymbol,
                       elementTypeSymbol,
                       untilAttribute.Terminator!,
                       out _,
                       out _,
                       out _)) {
          memberSymbol.Report(UNTIL_TERMINATOR_INVALID_RULE);
        }
      } else {
        var needsWrite =
            containerTypeSymbol.Implements<IBinarySerializable>() &&
            containerTypeSymbol.MemberNames.All(m => m != "Write");
        if (needsWrite && !untilAttribute.IncludeTerminator) {
          memberSymbol.Report(UNTIL_PREDICATE_REQUIRES_TERMINATOR_FOR_WRITE_RULE);
        }
      }

      return;
    }

    if (!string.IsNullOrEmpty(untilAttribute.Terminator)) {
      memberSymbol.Report(UNTIL_TERMINATOR_ONLY_VALID_FOR_PREDICATE_RULE);
    }

    if (!UntilHelper.TryFormatSentinelLiteral(
            untilAttribute.SentinelValue,
            sequenceMemberType.ElementType,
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
