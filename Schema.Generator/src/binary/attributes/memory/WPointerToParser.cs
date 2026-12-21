using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class WPointerToParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes) {
    var pointerToAttribute = boundAttributes.GetPointerTo();
    var keyedPointer = boundAttributes.GetKeyedPointer();
    if (pointerToAttribute == null && keyedPointer == null) {
      return memberType;
    }

    if (memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          PointerToAttribute = pointerToAttribute,
          KeyedPointer = keyedPointer,
      };
    }

    if (pointerToAttribute != null &&
        memberTypeInfo is ISequenceTypeInfo {
            ArrayRank: 1,
            ElementTypeInfo: IIntegerTypeInfo { IsNullable: false }
        } &&
        memberType is SequenceMemberType {
            ElementType: IntegerMemberType seqElemInt
        } seqMemberType) {
      return seqMemberType with {
          ElementType = seqElemInt with {
              PointerToAttribute = pointerToAttribute,
          },
      };
    }

    return memberType;
  }
}