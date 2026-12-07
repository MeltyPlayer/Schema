using System.Linq;

using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WLengthOfStringParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType) {
    var lengthOfStringAttributes =
        memberBetterSymbol.GetBoundAttributes<WLengthOfStringAttribute,
                              BoundLengthOfString>()
                          .ToArray();
    if (lengthOfStringAttributes.Length == 0) {
      return memberType;
    }

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          LengthOfStringMembers =
          lengthOfStringAttributes
              .Select<BoundLengthOfString, IMemberReference>(
                  attr => attr.OtherMember)
              .ToEquatableArray(),
      };
    }

    return memberType;
  }
}
