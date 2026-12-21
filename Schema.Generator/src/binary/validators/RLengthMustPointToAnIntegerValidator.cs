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

  public static readonly Rule
      RSEQUENCE_LENGTH_PASSED_INTEGER_SEQUENCE_RULE
          = new(
              $"Use {nameof(InnerRElementCountAttribute)} for per-element inner counts",
              $"Jagged sequence member '{{0}}' passed an integer sequence to {nameof(RElementCountAttribute)}/{nameof(RSequenceByteCountAttribute)}. Use {nameof(InnerRElementCountAttribute)} or {nameof(InnerRSequenceByteCountAttribute)} instead.");

  public static readonly Rule
      RINNER_SEQUENCE_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE
          = new(
              $"{nameof(InnerRElementCountAttribute)} must point to an integer or integer sequence",
              $"Jagged sequence member '{{0}}''s {nameof(InnerRElementCountAttribute)}/{nameof(InnerRSequenceByteCountAttribute)} must point to a non-nullable supported integer or 1D integer sequence.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (boundAttributes.GetSequenceLength() is {
            OtherMember: { } seqLenMember
        } && !IsValidScalarInteger_(seqLenMember)) {
      if (typeInfo is ISequenceTypeInfo { ElementTypeInfo: ISequenceTypeInfo } &&
          IsValidParallelIntegerSequence_(seqLenMember)) {
        memberSymbol.Report(
            RSEQUENCE_LENGTH_PASSED_INTEGER_SEQUENCE_RULE);
      } else {
        memberSymbol.Report(
            RSEQUENCE_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE);
      }
    }

    if (boundAttributes.GetStringLength() is {
            OtherMember: { } strLenMember
        } &&
        !IsValidScalarInteger_(strLenMember) &&
        !(typeInfo is ISequenceTypeInfo &&
          IsValidParallelIntegerSequence_(strLenMember))) {
      memberSymbol.Report(
          RSTRING_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE);
    }

    if (valueMember.MemberType is ISequenceMemberType {
            ElementType: ISequenceMemberType {
                LengthSourceType: SequenceCountType.OtherMember,
                LengthMember: { } innerLenMember
            }
        } &&
        !IsValidScalarInteger_(innerLenMember) &&
        !IsValidParallelIntegerSequence_(innerLenMember)) {
      memberSymbol.Report(
          RINNER_SEQUENCE_LENGTH_MUST_POINT_TO_AN_INTEGER_RULE);
    }
  }

  private static bool IsValidScalarInteger_(IMemberReference other)
    => other.IsInteger &&
       !other.IsNullable &&
       other.PrimitiveType is not (SchemaPrimitiveType.Int128
                                or SchemaPrimitiveType.UInt128);

  private static bool IsValidParallelIntegerSequence_(IMemberReference other)
    => other.IsSequence &&
       !other.IsNullable &&
       other.ReferencedSequenceType is SequenceType.MUTABLE_ARRAY
                                    or SequenceType.IMMUTABLE_ARRAY
                                    or SequenceType.MUTABLE_LIST
                                    or SequenceType.READ_ONLY_LIST
                                    or SequenceType.MEMORY
                                    or SequenceType.READ_ONLY_MEMORY &&
       other.SequenceElementIsInteger &&
       !other.SequenceElementIsNullable &&
       other.SequenceElementPrimitiveType is not (SchemaPrimitiveType.Int128
                                               or SchemaPrimitiveType.UInt128);
}

