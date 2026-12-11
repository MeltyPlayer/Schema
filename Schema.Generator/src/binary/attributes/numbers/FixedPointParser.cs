using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class FixedPointParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes) {
    var fixedPointAttribute
        = memberBetterSymbol.GetAttribute<FixedPointAttribute>();
    if (fixedPointAttribute == null) {
      return memberType;
    }

    if (memberTypeInfo is INumberTypeInfo &&
        memberType is FloatMemberType floatMemberType) {
      var totalBits = fixedPointAttribute.SignBits +
                      fixedPointAttribute.IntegerBits +
                      fixedPointAttribute.FractionBits;
      if (fixedPointAttribute.SignBits < 0 ||
          fixedPointAttribute.IntegerBits < 0 ||
          fixedPointAttribute.FractionBits < 0 ||
          totalBits is <= 0 or > 32) {
        memberBetterSymbol.ReportDiagnostic(Rules.NotSupported);
        return memberType;
      }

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