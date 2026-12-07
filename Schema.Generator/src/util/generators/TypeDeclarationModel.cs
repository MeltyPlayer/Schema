using System.Linq;

using Microsoft.CodeAnalysis;

using schema.util.symbols;

namespace schema.util.generators;

/// <summary>
/// Value-equatable type declaration metadata used to emit enclosing namespaces, nested types, and hint names.
/// </summary>
public sealed record TypeDeclarationModel(
    string FullTypeKey,
    string UniqueGeneratorName,
    string? NamespaceBlockLabel,
    EquatableArray<string> ContainingTypeHeaders,
    string DeclarationHeader,
    string Name,
    int Arity) {
  public static TypeDeclarationModel FromSymbol(INamedTypeSymbol symbol)
    => new(
        symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
        symbol.GetUniqueNameForGenerator(),
        symbol.GetNamespaceBlockLabel(),
        symbol.GetDeclaringTypesDownward()
              .Select(t => t.GetQualifiersAndNameAndGenericParametersFor())
              .ToEquatableArray(),
        symbol.GetQualifiersAndNameAndGenericParametersFor(),
        symbol.Name,
        symbol.GetArity());
}

