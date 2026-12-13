using System.Collections.Generic;
using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;


namespace schema.binary.validators;

public static class GraphValidator {
  static GraphValidator() {
    // Ensure Rule descriptors on ValidatorManager are initialized.
    _ = ValidatorManager.AllDiagnosticDescriptors;
  }

  public static ImmutableArray<SchemaTypeGraphNode> ExtractFromTypeDeclaration(
      TypeDeclarationSyntax typeSyntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel)
    => SchemaTypeGraphExtractor.ExtractFromTypeDeclaration(
        typeSyntax,
        typeSymbol,
        semanticModel);

  public static ImmutableArray<SchemaTypeGraphNode> ExtractNodesFromCompilation(
      Compilation compilation)
    => SchemaTypeGraphExtractor.ExtractNodesFromCompilation(compilation);

  public static ImmutableArray<SchemaGraphDiagnostic> Validate(
      IReadOnlyList<SchemaTypeGraphNode> rawNodes) {
    if (rawNodes.Count == 0) {
      return ImmutableArray<SchemaGraphDiagnostic>.Empty;
    }

    var graph = SchemaGraphContext.Build(rawNodes);
    var diagnostics = ImmutableArray.CreateBuilder<SchemaGraphDiagnostic>();

    QueueGraphValidator.Validate(graph, diagnostics);
    ProvideGraphValidator.Validate(graph, diagnostics);
    RwCounterpartGraphValidator.Validate(graph, diagnostics);

    return diagnostics.ToImmutable();
  }
}

