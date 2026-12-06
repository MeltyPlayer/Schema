using System.Linq;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WLengthOfSequenceParser : IAttributeParser {
  public void ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                  ITypeInfo memberTypeInfo,
                                  IMemberType memberType) {
    var lengthOfSequenceAttributes =
        memberBetterSymbol.GetBoundAttributes<WLengthOfSequenceAttribute,
                              BoundLengthOfSequence>()
                          .ToArray();
    if (lengthOfSequenceAttributes.Length == 0) {
      return;
    }

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is BinarySchemaContainerParser.IntegerMemberType
            integerMemberType) {
      integerMemberType.LengthOfSequenceMembers =
          lengthOfSequenceAttributes.Select(attr => attr.OtherMember)
                                    .ToArray();
    }
  }
}