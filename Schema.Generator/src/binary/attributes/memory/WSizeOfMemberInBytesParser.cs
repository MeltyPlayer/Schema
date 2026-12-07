using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WSizeOfMemberInBytesParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType) {
    var sizeOfAttribute =
        memberBetterSymbol.GetBoundAttribute<WSizeOfMemberInBytesAttribute,
            BoundSizeOfMemberInBytes>();
    if (sizeOfAttribute == null) {
      return memberType;
    }

    AccessChainUtil.AssertAllNodesInTypeChainUntilTargetUseBinarySchema(
        memberBetterSymbol,
        sizeOfAttribute.AccessChainToOtherMember);

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          AccessChainToSizeOf = sizeOfAttribute.AccessChainToOtherMember,
      };
    }

    return memberType;
  }
}