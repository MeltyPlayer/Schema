using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WSizeOfMemberInBytesParser : IAttributeParser {
  public void ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                  ITypeInfo memberTypeInfo,
                                  IMemberType memberType) {
    var sizeOfAttribute =
        memberBetterSymbol.GetBoundAttribute<WSizeOfMemberInBytesAttribute,
            BoundSizeOfMemberInBytes>();
    if (sizeOfAttribute == null) {
      return;
    }

    AccessChainUtil.AssertAllNodesInTypeChainUntilTargetUseBinarySchema(
        memberBetterSymbol,
        sizeOfAttribute.AccessChainToOtherMember);

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is BinarySchemaContainerParser.IntegerMemberType
            integerMemberType) {
      integerMemberType.AccessChainToSizeOf =
          sizeOfAttribute.AccessChainToOtherMember;
    }
  }
}