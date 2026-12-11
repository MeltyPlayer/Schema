using System.Collections.Generic;
using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;


namespace schema.binary.validators;

public static class SectionGraphAnalyzer {
  static SectionGraphAnalyzer() {
    // Ensure Rule descriptors on ValidatorManager are initialized.
    _ = ValidatorManager.AllDiagnosticDescriptors;
  }

  public static ImmutableArray<SectionGraphNode> ExtractFromTypeDeclaration(
      TypeDeclarationSyntax typeSyntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel)
    => SchemaTypeGraphExtractor.ExtractFromTypeDeclaration(
        typeSyntax,
        typeSymbol,
        semanticModel);

  public static ImmutableArray<SectionGraphNode> ExtractNodesFromCompilation(
      Compilation compilation)
    => SchemaTypeGraphExtractor.ExtractNodesFromCompilation(compilation);

  public static ImmutableArray<SectionGraphDiagnostic> Validate(
      IReadOnlyList<SectionGraphNode> rawNodes) {
    if (rawNodes.Count == 0) {
      return ImmutableArray<SectionGraphDiagnostic>.Empty;
    }

    var graph = SchemaGraphContext.Build(rawNodes);
    var diagnostics = ImmutableArray.CreateBuilder<SectionGraphDiagnostic>();

    QueueGraphValidator.Validate(graph, diagnostics);
    ProvideGraphValidator.Validate(graph, diagnostics);
    RwCounterpartGraphValidator.Validate(graph, diagnostics);

    return diagnostics.ToImmutable();
  }
}
