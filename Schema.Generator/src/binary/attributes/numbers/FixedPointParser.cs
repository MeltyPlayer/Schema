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

    var targetFloat = memberType switch {
        FloatMemberType f => f,
        SequenceMemberType { ElementType: FloatMemberType ef } => ef,
        _ => null,
    };
    var targetIsFloat =
        memberTypeInfo is INumberTypeInfo ||
        memberTypeInfo is ISequenceTypeInfo {
            ElementTypeInfo: INumberTypeInfo
        };
    if (targetIsFloat && targetFloat != null) {
      var totalBits = fixedPointAttribute.SignBits +
                      fixedPointAttribute.IntegerBits +
                      fixedPointAttribute.FractionBits;
      if (fixedPointAttribute.SignBits is < 0 or > 1 ||
          fixedPointAttribute.IntegerBits < 0 ||
          fixedPointAttribute.FractionBits < 0 ||
          totalBits is <= 0 or > 64) {
        memberBetterSymbol.ReportDiagnostic(Rules.NotSupported);
        return memberType;
      }

      var updatedFloat = targetFloat with {
          FixedPoint = new FixedPointModel(
              fixedPointAttribute.SignBits,
              fixedPointAttribute.IntegerBits,
              fixedPointAttribute.FractionBits,
              fixedPointAttribute.IntegerType),
      };
      return memberType is SequenceMemberType seq
          ? seq with { ElementType = updatedFloat }
          : updatedFloat;
    }

    return memberType;
  }
}