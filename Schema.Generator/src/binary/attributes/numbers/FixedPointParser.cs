using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class FixedPointParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType) {
    var fixedPointAttribute
        = memberBetterSymbol.GetAttribute<FixedPointAttribute>();
    if (fixedPointAttribute == null) {
      return memberType;
    }

    if (memberTypeInfo is INumberTypeInfo &&
        memberType is FloatMemberType floatMemberType) {
      return floatMemberType with {
          FixedPoint = new FixedPointModel(
              fixedPointAttribute.SignBits,
              fixedPointAttribute.IntegerBits,
              fixedPointAttribute.FractionBits,
              fixedPointAttribute.IntegerType),
      };
    }

    return memberType;
  }
}