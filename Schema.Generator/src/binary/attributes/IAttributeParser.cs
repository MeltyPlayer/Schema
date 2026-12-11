using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal interface IAttributeParser {
  IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                  ITypeInfo memberTypeInfo,
                                  IMemberType memberType,
                                  BoundMemberAttributes boundAttributes);
}