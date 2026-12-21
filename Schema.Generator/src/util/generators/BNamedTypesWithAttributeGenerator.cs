using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.util.generators;

public abstract class BNamedTypesWithAttributeGenerator<TAttribute, TModel>
    : BMappedNamedTypesWithAttributeGenerator<TAttribute, TModel>
    where TAttribute : Attribute
    where TModel : class, IEquatable<TModel> {
  internal abstract TModel ParseModel(
      INamedTypeSymbol symbol,
      SemanticModel semanticModel,
      TypeDeclarationSyntax syntax);

  internal abstract IEnumerable<(string fileName, string source)>
      GenerateSourcesForModel(TModel model);

  protected sealed override TModel Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel,
      BetterSymbolCache symbolCache)
    => this.ParseModel(typeSymbol, semanticModel, syntax);

  public sealed override IEnumerable<DiagnosticModel>
      GetDiagnosticsForMappedNamedType(TModel mapped)
    => Array.Empty<DiagnosticModel>();

  public sealed override IEnumerable<(string fileName, string source)>
      GenerateSourcesForMappedNamedType(TModel mapped)
    => this.GenerateSourcesForModel(mapped);
}