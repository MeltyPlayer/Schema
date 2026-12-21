using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.diagnostics;


namespace schema.binary.validators;

internal static class LabelGraphValidator {
  public static void Validate(
      SchemaGraphContext graph,
      ImmutableArray<SchemaGraphDiagnostic>.Builder diagnostics) {
    var nodesByKey = graph.NodesByKey;

    var serializableParentEdges =
        new Dictionary<string, List<ResolvedParentEdge>>(StringComparer.Ordinal);
    foreach (var kvp in graph.ParentEdgesByChild) {
      var filtered = kvp.Value
                        .Where(edge => nodesByKey.TryGetValue(edge.ParentKey, out var parentNode) &&
                                       parentNode.IsSerializable)
                        .ToList();
      if (filtered.Count > 0) {
        serializableParentEdges[kvp.Key] = filtered;
      }
    }

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface ||
          node.IsGenericDefinition ||
          !node.IsSerializable ||
          node.LabelPointers.Count == 0) {
        continue;
      }

      var scopeRoots = FindScopeRoots_(node.TypeKey, nodesByKey, serializableParentEdges);

      foreach (var ptr in node.LabelPointers) {
        var canonicalKey = ptr.LabelKey.CanonicalKey;

        // First check node's own subtree unconditionally/conditionally.
        InspectSubtree_(
            node,
            canonicalKey,
            nodesByKey,
            graph.ImplementersByBaseKey,
            out var foundInOwnSubtree,
            out var unconditionalInOwnSubtree,
            out var sawOpenInOwnSubtree);

        if (unconditionalInOwnSubtree) {
          continue;
        }

        if (!ptr.IsNullable && foundInOwnSubtree) {
          ReportConditional_(diagnostics, node, ptr);
          continue;
        }

        var missingRoot = (SchemaTypeGraphNode?) null;
        var hasConditionalViolation = false;
        var sawOpenAny = sawOpenInOwnSubtree;

        foreach (var rootKey in scopeRoots) {
          if (!nodesByKey.TryGetValue(rootKey, out var rootNode)) {
            continue;
          }

          InspectSubtree_(
              rootNode,
              canonicalKey,
              nodesByKey,
              graph.ImplementersByBaseKey,
              out var foundInScope,
              out var unconditionalInScope,
              out var sawOpenInScope);
          if (sawOpenInScope) {
            sawOpenAny = true;
          }

          if (!foundInScope) {
            if (!sawOpenInScope && missingRoot == null) {
              missingRoot = rootNode;
            }
          } else if (!ptr.IsNullable && !unconditionalInScope) {
            hasConditionalViolation = true;
          }
        }

        if (missingRoot != null && !sawOpenAny) {
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: missingRoot.TypeKey,
              TargetHasBinarySchema: missingRoot.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  LabelValidator.MISSING_MARK_LABEL_RULE.DiagnosticDescriptor,
                  missingRoot.Location.ToLocation(),
                  missingRoot.DisplayName,
                  ptr.LabelKey.FormatForValidatorArg(),
                  node.DisplayName)));
        } else if (hasConditionalViolation && !ptr.IsNullable) {
          ReportConditional_(diagnostics, node, ptr);
        }
      }
    }
  }

  private static void ReportConditional_(
      ImmutableArray<SchemaGraphDiagnostic>.Builder diagnostics,
      SchemaTypeGraphNode node,
      LabelPointerEntry ptr)
    => diagnostics.Add(new SchemaGraphDiagnostic(
        TargetTypeKey: node.TypeKey,
        TargetHasBinarySchema: node.HasBinarySchemaAttribute,
        Diagnostic: DiagnosticModel.Create(
            LabelValidator.POINTER_TO_CONDITIONAL_LABEL_RULE.DiagnosticDescriptor,
            ptr.Location.ToLocation(),
            ptr.MemberName,
            ptr.LabelKey.FormatForValidatorArg())));

  private static List<string> FindScopeRoots_(
      string startKey,
      IReadOnlyDictionary<string, SchemaTypeGraphNode> nodesByKey,
      IReadOnlyDictionary<string, List<ResolvedParentEdge>> parentEdges) {
    var roots = new HashSet<string>(StringComparer.Ordinal);
    var visited = new HashSet<string>(StringComparer.Ordinal);
    var queue = new Queue<string>();
    queue.Enqueue(startKey);
    visited.Add(startKey);

    while (queue.Count > 0) {
      var curKey = queue.Dequeue();
      if (!nodesByKey.TryGetValue(curKey, out var curNode)) {
        continue;
      }

      if (curNode.HasPositionOriginBoundary ||
          !parentEdges.TryGetValue(curKey, out var parents) ||
          parents.Count == 0) {
        roots.Add(curKey);
        continue;
      }

      foreach (var edge in parents) {
        if (visited.Add(edge.ParentKey)) {
          queue.Enqueue(edge.ParentKey);
        }
      }
    }

    if (roots.Count == 0) {
      roots.Add(startKey);
    }

    return roots.OrderBy(k => k, StringComparer.Ordinal).ToList();
  }

  private static void InspectSubtree_(
      SchemaTypeGraphNode rootNode,
      string canonicalLabelKey,
      IReadOnlyDictionary<string, SchemaTypeGraphNode> nodesByKey,
      IReadOnlyDictionary<string, List<string>> implementersByBaseKey,
      out bool foundAny,
      out bool foundUnconditional,
      out bool sawOpenBinarySerializable) {
    foundAny = false;
    foundUnconditional = false;
    sawOpenBinarySerializable = false;

    // BFS tracking whether we have seen an unconditional path vs only conditional paths.
    var visited = new Dictionary<string, bool>(StringComparer.Ordinal);
    var queue = new Queue<(SchemaTypeGraphNode Node, bool IsConditionalPath)>();
    queue.Enqueue((rootNode, false));
    visited[rootNode.TypeKey] = false;

    while (queue.Count > 0) {
      var (cur, pathIsConditional) = queue.Dequeue();

      if (cur.HasOpenBinarySerializableMember) {
        sawOpenBinarySerializable = true;
      }

      foreach (var mark in cur.MarkedLabels) {
        if (mark.LabelKey.CanonicalKey == canonicalLabelKey) {
          foundAny = true;
          if (!pathIsConditional && !mark.IsConditional) {
            foundUnconditional = true;
          }
        }
      }

      foreach (var childRef in cur.DirectChildren) {
        if (!nodesByKey.TryGetValue(childRef.TargetTypeKey, out var targetNode)) {
          continue;
        }

        if (!targetNode.IsAbstractOrInterface && !targetNode.IsGenericDefinition) {
          EnqueueChild_(targetNode, pathIsConditional || childRef.IsMultipleOrNullable);
        } else if (!childRef.IsUnionCaseExplicit &&
                   implementersByBaseKey.TryGetValue(targetNode.TypeKey, out var implKeys)) {
          foreach (var implKey in implKeys) {
            if (nodesByKey.TryGetValue(implKey, out var implNode)) {
              // Interface/base polymorphic dispatch means each implementer is effectively conditional.
              EnqueueChild_(implNode, true);
            }
          }
        }
      }
    }

    void EnqueueChild_(SchemaTypeGraphNode childNode, bool childConditional) {
      if (childNode.HasPositionOriginBoundary) {
        return;
      }

      if (visited.TryGetValue(childNode.TypeKey, out var existingConditional)) {
        if (!existingConditional || childConditional) {
          return;
        }
      }

      visited[childNode.TypeKey] = childConditional;
      queue.Enqueue((childNode, childConditional));
    }
  }
}
