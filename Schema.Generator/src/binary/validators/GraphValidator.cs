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

  public static EquatableArray<ScopeTrackingNodeSummary> ExtractTrackingSummaries(
      ImmutableArray<SchemaTypeGraphNode> rawNodes) {
    if (rawNodes.IsDefaultOrEmpty) {
      return EquatableArray<ScopeTrackingNodeSummary>.Empty;
    }

    var builder = ImmutableArray.CreateBuilder<ScopeTrackingNodeSummary>();
    for (var i = 0; i < rawNodes.Length; ++i) {
      var node = rawNodes[i];
      if (node.ScopeTrackedTypeKeys.IsEmpty &&
          node.DomainBaseAndInterfaceKeys.IsEmpty) {
        continue;
      }

      builder.Add(
          new ScopeTrackingNodeSummary(
              node.TypeKey,
              node.DomainBaseAndInterfaceKeys,
              node.ScopeTrackedTypeKeys));
    }

    return builder.Count == 0
        ? EquatableArray<ScopeTrackingNodeSummary>.Empty
        : new EquatableArray<ScopeTrackingNodeSummary>(builder.ToImmutable());
  }

  public static EquatableArray<string> GetScopeTrackedTypeKeys(
      ImmutableArray<EquatableArray<ScopeTrackingNodeSummary>> batches) {
    if (batches.IsDefaultOrEmpty) {
      return EquatableArray<string>.Empty;
    }

    var tracked = new HashSet<string>(StringComparer.Ordinal);
    for (var b = 0; b < batches.Length; ++b) {
      var batch = batches[b];
      for (var n = 0; n < batch.Count; ++n) {
        var keys = batch[n].ScopeTrackedTypeKeys;
        for (var k = 0; k < keys.Count; ++k) {
          tracked.Add(keys[k]);
        }
      }
    }

    if (tracked.Count == 0) {
      return EquatableArray<string>.Empty;
    }

    foreach (var batch in batches) {
      foreach (var node in batch) {
        var baseKeys = node.DomainBaseAndInterfaceKeys;
        for (var i = 0; i < baseKeys.Count; ++i) {
          if (tracked.Contains(baseKeys[i])) {
            tracked.Add(node.TypeKey);
            break;
          }
        }
      }
    }

    var extraElemKeys = new List<string>();
    foreach (var key in tracked) {
      var hashIdx = key.IndexOf('#');
      if (hashIdx <= 0) {
        continue;
      }

      var baseKey = key.Substring(0, hashIdx);
      var suffix = key.Substring(hashIdx);
      foreach (var batch in batches) {
        foreach (var node in batch) {
          for (var i = 0; i < node.DomainBaseAndInterfaceKeys.Count; ++i) {
            if (node.DomainBaseAndInterfaceKeys[i] == baseKey) {
              extraElemKeys.Add(node.TypeKey + suffix);
              break;
            }
          }
        }
      }
    }
    foreach (var ek in extraElemKeys) {
      tracked.Add(ek);
    }

    return tracked.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray();
  }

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

    var extraElemKeys = new List<string>();
    foreach (var key in tracked) {
      var hashIdx = key.IndexOf('#');
      if (hashIdx <= 0) {
        continue;
      }

      var baseKey = key.Substring(0, hashIdx);
      var suffix = key.Substring(hashIdx);
      foreach (var node in rawNodes) {
        if (node.DomainBaseAndInterfaceKeys.Contains(baseKey)) {
          extraElemKeys.Add(node.TypeKey + suffix);
        }
      }
    }
    foreach (var ek in extraElemKeys) {
      tracked.Add(ek);
    }

    return tracked.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray();
  }

  public static ImmutableArray<SchemaGraphDiagnostic> Validate(
      IReadOnlyList<SchemaTypeGraphNode> rawNodes) {
    if (rawNodes.Count == 0) {
      return ImmutableArray<SchemaGraphDiagnostic>.Empty;
    }

    var hasQueues = false;
    var hasBasePos = false;
    var hasRequiredInjects = false;
    var hasRwWork = false;
    foreach (var node in rawNodes) {
      if (node.UsedQueues.Count > 0 || node.EmitQueues.Count > 0) {
        hasQueues = true;
      }

      if (!node.IsAbstractOrInterface && !node.IsGenericDefinition) {
        if (node.IsSerializable && node.SizeOfBasePositionScopeEntries.Count > 0) {
          hasBasePos = true;
        }

        if (node.RequiredInjects.Count > 0) {
          hasRequiredInjects = true;
        }

        if (node.HasBinarySchemaAttribute &&
            node.NeedsRead &&
            node.NeedsWrite &&
            node.RwEntries.Count > 0) {
          hasRwWork = true;
        }
      }

      if (hasQueues && hasBasePos && hasRequiredInjects && hasRwWork) {
        break;
      }
    }

    if (!hasQueues && !hasBasePos && !hasRequiredInjects && !hasRwWork) {
      return ImmutableArray<SchemaGraphDiagnostic>.Empty;
    }

    var graph = SchemaGraphContext.Build(
        rawNodes,
        buildImplementers: hasQueues || hasRwWork,
        buildParentEdges: hasQueues || hasBasePos || hasRequiredInjects,
        includeProvidedKeysOnEdges: hasRequiredInjects);
    var diagnostics = ImmutableArray.CreateBuilder<SchemaGraphDiagnostic>();

    if (hasQueues) {
      QueueGraphValidator.Validate(graph, diagnostics);
    }

    if (hasBasePos) {
      BasePositionScopeGraphValidator.Validate(graph, diagnostics);
    }

    if (hasRequiredInjects) {
      ProvideGraphValidator.Validate(graph, diagnostics);
    }

    if (hasRwWork) {
      RwCounterpartGraphValidator.Validate(graph, diagnostics);
    }

    return diagnostics.ToImmutable();
  }
}

