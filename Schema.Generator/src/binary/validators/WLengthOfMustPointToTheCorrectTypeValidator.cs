using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class WLengthOfMustPointToTheCorrectTypeValidator
    : IValueMemberValidator {
  public static readonly Rule
      WLENGTH_OF_SEQUENCE_MUST_POINT_TO_A_SEQUENCE_RULE
          = new(
              $"{nameof(WElementCountOfAttribute)} must point to a sequence",
              $"Member '{{0}}''s {nameof(WElementCountOfAttribute)} points to a member that is not a sequence.");

  public static readonly Rule
      WLENGTH_OF_STRING_MUST_POINT_TO_A_STRING_RULE
          = new(
              $"{nameof(WCharCountOfAttribute)} must point to a string",
              $"Member '{{0}}''s {nameof(WCharCountOfAttribute)} points to a member that is not a string.");

  public static readonly Rule
      WSTRING_BYTE_COUNT_OF_MUST_POINT_TO_A_STRING_RULE
          = new(
              $"{nameof(WStringByteCountOfAttribute)} must point to a string",
              $"Member '{{0}}''s {nameof(WStringByteCountOfAttribute)} points to a member that is not a string.");

  public static readonly Rule
      WBYTE_LENGTH_OF_MUST_POINT_TO_A_SEQUENCE_RULE
          = new(
              $"{nameof(WSequenceByteCountOfAttribute)} must point to a sequence",
              $"Member '{{0}}''s {nameof(WSequenceByteCountOfAttribute)} points to a member that is not a sequence.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var isParallelSeq = typeInfo is ISequenceTypeInfo;
    if (boundAttributes.GetLengthOfSequences().Any(a =>
            !a.IsByteLength &&
            (isParallelSeq
                ? !(a.OtherMember.IsSequence && a.OtherMember.SequenceElementIsSequence)
                : !a.OtherMember.IsSequence))) {
      memberSymbol.Report(WLENGTH_OF_SEQUENCE_MUST_POINT_TO_A_SEQUENCE_RULE);
    }
    if (boundAttributes.GetLengthOfSequences().Any(a =>
            a.IsByteLength &&
            (isParallelSeq
                ? !(a.OtherMember.IsSequence && a.OtherMember.SequenceElementIsSequence)
                : !a.OtherMember.IsSequence))) {
      memberSymbol.Report(WBYTE_LENGTH_OF_MUST_POINT_TO_A_SEQUENCE_RULE);
    }
    if (boundAttributes.GetLengthOfStrings().Any(a =>
            !a.IsByteLength &&
            (isParallelSeq
                ? !(a.OtherMember.IsSequence && a.OtherMember.SequenceElementIsString)
                : !a.OtherMember.IsString))) {
      memberSymbol.Report(WLENGTH_OF_STRING_MUST_POINT_TO_A_STRING_RULE);
    }
    if (boundAttributes.GetLengthOfStrings().Any(a =>
            a.IsByteLength &&
            (isParallelSeq
                ? !(a.OtherMember.IsSequence && a.OtherMember.SequenceElementIsString)
                : !a.OtherMember.IsString))) {
      memberSymbol.Report(WSTRING_BYTE_COUNT_OF_MUST_POINT_TO_A_STRING_RULE);
    }
  }
}