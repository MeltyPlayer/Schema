using schema.binary.attributes;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.parser;

internal sealed class WHasValueParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(
      IBetterSymbol memberBetterSymbol,
      ITypeInfo memberTypeInfo,
      IMemberType memberType,
      BoundMemberAttributes boundAttributes) {
    var hasValues = boundAttributes.GetHasValues();
    if (hasValues.Count == 0) {
      return memberType;
    }

    if (memberTypeInfo is IIntegerTypeInfo or IBoolTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      return integerMemberType with {
          HasValueMembers = hasValues.ToEquatableArray(),
      };
    }

    return memberType;
  }
}

