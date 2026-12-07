using System.Linq;

using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WLengthOfSequenceParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType) {
    var lengthOfSequenceAttributes =
        memberBetterSymbol.GetBoundAttributes<WLengthOfSequenceAttribute,
                              BoundLengthOfSequence>()
                          .ToArray();
    if (lengthOfSequenceAttributes.Length == 0) {
      return memberType;
    }

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          LengthOfSequenceMembers =
          lengthOfSequenceAttributes.Select(attr => attr.OtherMember)
                                    .ToEquatableArray(),
      };
    }

    return memberType;
  }
}