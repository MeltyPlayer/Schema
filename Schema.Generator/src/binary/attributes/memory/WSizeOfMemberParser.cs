using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WSizeOfMemberParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes) {
    var sizeOfAttribute = boundAttributes.GetSizeOfMember();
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
          SizeOfMemberBytesPerUnit = sizeOfAttribute.BytesPerUnit,
          SizeOfMemberIncludedHeaderBytes = sizeOfAttribute.IncludedHeaderBytes,
      };
    }

    return memberType;
  }
}

