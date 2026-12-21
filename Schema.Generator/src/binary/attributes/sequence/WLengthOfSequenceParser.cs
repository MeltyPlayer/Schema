using System.Linq;

using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WLengthOfSequenceParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes) {
    var lengthOfSequenceAttributes = boundAttributes.GetLengthOfSequences();
    if (lengthOfSequenceAttributes.Count == 0) {
      return memberType;
    }

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          LengthOfSequenceMembers =
          lengthOfSequenceAttributes.Where(attr => !attr.IsByteLength)
                                    .Select(attr => attr.OtherMember)
                                    .ToEquatableArray(),
          ByteLengthOfSequenceMembers =
          lengthOfSequenceAttributes.Where(attr => attr.IsByteLength)
                                    .Select(attr => attr.OtherMember)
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
              LengthOfSequenceMembers =
              lengthOfSequenceAttributes.Where(attr => !attr.IsByteLength)
                                        .Select(attr => attr.OtherMember)
                                        .ToEquatableArray(),
              ByteLengthOfSequenceMembers =
              lengthOfSequenceAttributes.Where(attr => attr.IsByteLength)
                                        .Select(attr => attr.OtherMember)
                                        .ToEquatableArray(),
          },
      };
    }

    return memberType;
  }
}