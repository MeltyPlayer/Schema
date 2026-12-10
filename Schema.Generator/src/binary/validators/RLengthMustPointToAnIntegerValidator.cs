using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RLengthMustPointToAnIntegerValidator
    : IValueMemberValidator {
  public static readonly Rule
      RSEQUENCE_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE
          = new(
              $"{nameof(RSequenceLengthAttribute)} must point to an integer",
              $"Sequence member '{{0}}''s {nameof(RSequenceLengthAttribute)} must point to a member that is an integer.");

  public static readonly Rule
      RSTRING_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE
          = new(
              $"{nameof(RStringLengthAttribute)} must point to an integer",
              $"String member '{{0}}''s {nameof(RStringLengthAttribute)} must point to a member that is an integer.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember) {
    if (memberSymbol.GetBoundAttribute<RSequenceLengthAttribute,
                ISequenceLengthAttribute>() is {
            OtherMember.IsInteger: false
        }) {
      memberSymbol.Report(
          RSEQUENCE_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE);
    }

    if (memberSymbol.GetBoundAttribute<RStringLengthAttribute,
                IStringLengthAttribute>() is {
            OtherMember.IsInteger: false
        }) {
      memberSymbol.Report(
          RSTRING_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE);
    }
  }
}

