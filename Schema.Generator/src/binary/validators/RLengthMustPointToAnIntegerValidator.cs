using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RLengthMustPointToAnIntegerValidator
    : IValueMemberValidator {
  public static readonly Rule
      RSEQUENCE_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE
          = new(
              $"{nameof(RElementCountAttribute)} must point to an integer",
              $"Sequence member '{{0}}''s {nameof(RElementCountAttribute)} must point to a member that is an integer.");

  public static readonly Rule
      RSTRING_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE
          = new(
              $"{nameof(RCharCountAttribute)} must point to an integer",
              $"String member '{{0}}''s {nameof(RCharCountAttribute)} must point to a member that is an integer.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (boundAttributes.GetSequenceLength() is {
            OtherMember: { } seqLenMember
        } && IsInvalidIntegerSource_(seqLenMember)) {
      memberSymbol.Report(
          RSEQUENCE_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE);
    }

    if (boundAttributes.GetStringLength() is {
            OtherMember: { } strLenMember
        } && IsInvalidIntegerSource_(strLenMember)) {
      memberSymbol.Report(
          RSTRING_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE);
    }
  }

  private static bool IsInvalidIntegerSource_(IMemberReference other)
    => !other.IsInteger ||
       other.IsNullable ||
       other.PrimitiveType is SchemaPrimitiveType.Int128
                           or SchemaPrimitiveType.UInt128;
}

