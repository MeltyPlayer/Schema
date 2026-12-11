using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WPointerToParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes) {
    var pointerToAttribute = boundAttributes.GetPointerTo();
    if (pointerToAttribute == null) {
      return memberType;
    }

    AccessChainUtil.AssertAllNodesInTypeChainUntilTargetUseBinarySchema(
        memberBetterSymbol,
        pointerToAttribute.AccessChainToOtherMember);
    if (pointerToAttribute.AccessChainToBaseMember != null) {
      AccessChainUtil.AssertAllNodesInTypeChainUntilTargetUseBinarySchema(
          memberBetterSymbol,
          pointerToAttribute.AccessChainToBaseMember);
    }

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          PointerToAttribute = pointerToAttribute,
      };
    }

    return memberType;
  }
}