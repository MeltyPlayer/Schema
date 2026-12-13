using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class WireTypeValidator : IValueMemberValidator {
  public static readonly Rule UNSUPPORTED_INTEGER_WIRE_TYPE_RULE
      = new(
          "Unsupported integer wire type",
          "Type '{1}' is not a supported integer wire type on member '{0}'. Supported types: sbyte, byte, short, ushort, int, uint, long, ulong.");

  public static readonly Rule UNSUPPORTED_NUMBER_WIRE_TYPE_RULE
      = new(
          "Unsupported number wire type",
          "Type '{1}' is not a supported numeric wire type on member '{0}'. Supported types: sbyte, byte, short, ushort, int, uint, long, ulong, Half, float, double.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    foreach (var attrData in memberSymbol.Symbol.GetAttributes()) {
      var attrClass = attrData.AttributeClass;
      if (attrClass == null ||
          !WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
              attrData,
              out var typeSymbol)) {
        continue;
      }

      if (attrClass.IsAttribute<NumberFormatAttribute>()) {
        if (!WireTypeSymbolConverter.TryToNumberType(typeSymbol, out _)) {
          Report_(memberSymbol, attrData, UNSUPPORTED_NUMBER_WIRE_TYPE_RULE,
                  typeSymbol?.ToDisplayString() ?? "<null>");
        }
        continue;
      }

      if (attrClass.IsAttribute<IntegerFormatAttribute>() ||
          attrClass.IsAttribute<ElementCountAttribute>() ||
          attrClass.IsAttribute<SequenceByteCountAttribute>() ||
          attrClass.IsAttribute<CharCountAttribute>() ||
          attrClass.IsAttribute<StringByteCountAttribute>() ||
          attrClass.IsAttribute<ScopedSizeAttribute>() ||
          attrClass.IsAttribute<PointersToElementsAttribute>() ||
          attrClass.IsAttribute<PointersToElementsOrNullAttribute>() ||
          attrClass.IsAttribute<RPointersToElementsAttribute>() ||
          attrClass.IsAttribute<RPointersToElementsOrNullAttribute>() ||
          attrClass.IsAttribute<IfAttribute>()) {
        if (!WireTypeSymbolConverter.TryToIntegerType(typeSymbol, out _)) {
          Report_(memberSymbol, attrData, UNSUPPORTED_INTEGER_WIRE_TYPE_RULE,
                  typeSymbol?.ToDisplayString() ?? "<null>");
        }
      }
    }
  }

  private static void Report_(
      IBetterSymbol memberSymbol,
      Microsoft.CodeAnalysis.AttributeData attrData,
      Rule rule,
      string typeName) {
    var location = attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
                   memberSymbol.Symbol.Locations.FirstOrDefault();
    memberSymbol.ReportDiagnosticModel(
        DiagnosticModel.Create(
            rule.DiagnosticDescriptor,
            location,
            memberSymbol.Name,
            typeName));
  }
}
