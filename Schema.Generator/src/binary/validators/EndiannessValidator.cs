using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class EndiannessValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule CONFLICTING_ENDIANNESS_RULE
      = new(
          "Conflicting endianness attributes",
          "'{0}' specifies multiple conflicting endianness attributes ([BigEndian], [LittleEndian], [Endianness]).");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var attrs = containerSymbol.GetAttributes<EndiannessAttribute>().ToArray();
    if (attrs.Length > 1 &&
        attrs.Select(a => a.Endianness).Distinct().Count() > 1) {
      containerSymbol.Report(CONFLICTING_ENDIANNESS_RULE);
    }
  }

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var attrs = memberSymbol.GetAttributes<EndiannessAttribute>().ToArray();
    if (attrs.Length > 1 &&
        attrs.Select(a => a.Endianness).Distinct().Count() > 1) {
      memberSymbol.Report(CONFLICTING_ENDIANNESS_RULE);
    }
  }
}

