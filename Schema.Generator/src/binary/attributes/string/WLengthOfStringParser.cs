using System.Linq;

using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WLengthOfStringParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes) {
    var lengthOfStringAttributes = boundAttributes.GetLengthOfStrings();
    if (lengthOfStringAttributes.Count == 0) {
      return memberType;
    }

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          LengthOfStringMembers =
          lengthOfStringAttributes
              .Where(a => !a.IsByteLength)
              .Select<BoundLengthOfString, IMemberReference>(
                  attr => attr.OtherMember)
              .ToEquatableArray(),
          ByteLengthOfStringMembers =
          lengthOfStringAttributes
              .Where(a => a.IsByteLength)
              .Select<BoundLengthOfString, IMemberReference>(
                  attr => attr.OtherMember)
              .ToEquatableArray(),
      };
    }

    if (memberTypeInfo is ISequenceTypeInfo {
            ArrayRank: 1,
            ElementTypeInfo: IIntegerTypeInfo { IsNullable: false }
        } &&
        memberType is SequenceMemberType {
            ElementType: IntegerMemberType seqElemInt
        } seqMemberType) {
      return seqMemberType with {
          ElementType = seqElemInt with {
              LengthOfStringMembers =
              lengthOfStringAttributes
                  .Where(a => !a.IsByteLength)
                  .Select<BoundLengthOfString, IMemberReference>(
                      attr => attr.OtherMember)
                  .ToEquatableArray(),
              ByteLengthOfStringMembers =
              lengthOfStringAttributes
                  .Where(a => a.IsByteLength)
                  .Select<BoundLengthOfString, IMemberReference>(
                      attr => attr.OtherMember)
                  .ToEquatableArray(),
          },
      };
    }

    return memberType;
  }
}
