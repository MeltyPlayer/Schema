using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.generators;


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

  public static EquatableArray<string> GetScopeTrackedTypeKeys(
      IReadOnlyList<SchemaTypeGraphNode> rawNodes) {
    if (rawNodes.Count == 0) {
      return EquatableArray<string>.Empty;
    }

    var tracked = new HashSet<string>(StringComparer.Ordinal);
    foreach (var node in rawNodes) {
      foreach (var key in node.ScopeTrackedTypeKeys) {
        tracked.Add(key);
      }
    }

    if (tracked.Count == 0) {
      return EquatableArray<string>.Empty;
    }

    // Also mark concrete implementations of referenced interfaces / base classes.
    foreach (var node in rawNodes) {
      if (tracked.Contains(node.TypeKey)) {
        continue;
      }

      foreach (var baseKey in node.DomainBaseAndInterfaceKeys) {
        if (tracked.Contains(baseKey)) {
          tracked.Add(node.TypeKey);
          break;
        }
      }
    }

    return tracked.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray();
  }

  public static ImmutableArray<SchemaGraphDiagnostic> Validate(
      IReadOnlyList<SchemaTypeGraphNode> rawNodes) {
    if (rawNodes.Count == 0) {
      return ImmutableArray<SchemaGraphDiagnostic>.Empty;
    }

    var graph = SchemaGraphContext.Build(rawNodes);
    var diagnostics = ImmutableArray.CreateBuilder<SchemaGraphDiagnostic>();

    QueueGraphValidator.Validate(graph, diagnostics);
    BasePositionScopeGraphValidator.Validate(graph, diagnostics);
    ProvideGraphValidator.Validate(graph, diagnostics);
    RwCounterpartGraphValidator.Validate(graph, diagnostics);

    return diagnostics.ToImmutable();
  }
}

