using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.diagnostics;


namespace schema.binary.validators;

internal static class DeferredGraphValidator {
  public static void Validate(
      SchemaGraphContext graph,
      ImmutableArray<SchemaGraphDiagnostic>.Builder diagnostics) {
    var nodesByKey = graph.NodesByKey;
    var reportedMissing = new HashSet<(string TargetKey, string DeferredKey)>();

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
      if (node.IsAbstractOrInterface || node.IsGenericDefinition || !node.IsSerializable) {
        continue;
      }

      foreach (var deferredKey in node.UsedDeferred) {
        var canonicalKey = deferredKey.CanonicalKey;
        var hasSelfDeferral = node.HasDeferralFor(deferredKey);
        var maxDeferOrdinal = node.GetMaxDeferOrdinal(deferredKey);

        var failingTargets = SchemaGraphContext.FindFailingRootsUpward(
            node.TypeKey,
            nodesByKey,
            serializableParentEdges,
            stopAtPositionOriginBoundary: true,
            isSelfSatisfied: current =>
                ReferenceEquals(current, node) &&
                current.TryGetEmitOrdinal(deferredKey, out var selfEmitOrd) &&
                (!hasSelfDeferral || selfEmitOrd > maxDeferOrdinal),
            isEdgeSatisfied: edge =>
                nodesByKey.TryGetValue(edge.ParentKey, out var parentNode) &&
                parentNode.TryGetEmitOrdinal(deferredKey, out var parentEmitOrd) &&
                (!node.HasAnyDeferral && !hasSelfDeferral || parentEmitOrd > edge.MemberOrdinal));

        foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
          if (!reportedMissing.Add((failingKey, canonicalKey))) {
            continue;
          }

          var failingNode = nodesByKey[failingKey];
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: failingKey,
              TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor,
                  failingNode.Location.ToLocation(),
                  failingNode.DisplayName,
                  deferredKey.FormatForValidatorArg(),
                  node.DisplayName)));
        }
      }
    }

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition || !node.IsSerializable) {
        continue;
      }

      foreach (var deferredKey in node.EmitDeferred) {
        if (!node.TryGetEmitOrdinal(deferredKey, out var emitOrdinal)) {
          emitOrdinal = int.MaxValue;
        }

        if (node.ContainsUsedDeferred(deferredKey) &&
            (!node.HasDeferralFor(deferredKey) ||
             node.ContainsNonDeferralReference(deferredKey) ||
             node.GetMinDeferOrdinal(deferredKey) < emitOrdinal)) {
          continue;
        }

        var used = false;
        var sawOpenBinarySerializable = node.HasOpenBinarySerializableMember;
        var visited = new HashSet<string>(StringComparer.Ordinal) { node.TypeKey };
        var queue = new Queue<string>();

        foreach (var directChild in node.DirectChildren) {
          if (!nodesByKey.TryGetValue(directChild.TargetTypeKey, out var targetNode)) {
            continue;
          }

          if (!targetNode.IsAbstractOrInterface && !targetNode.IsGenericDefinition) {
            queue.Enqueue(targetNode.TypeKey);
          } else if (!directChild.IsUnionCaseExplicit &&
                     graph.ImplementersByBaseKey.TryGetValue(targetNode.TypeKey, out var implKeys)) {
            foreach (var implKey in implKeys) {
              queue.Enqueue(implKey);
            }
          }
        }

        while (queue.Count > 0 && !used) {
          var childKey = queue.Dequeue();
          if (!visited.Add(childKey)) {
            continue;
          }

          var childNode = nodesByKey[childKey];
          if (childNode.HasPositionOriginBoundary) {
            continue;
          }

          if (childNode.ContainsUsedDeferred(deferredKey)) {
            used = true;
            break;
          }

          if (childNode.ContainsEmitDeferred(deferredKey)) {
            continue;
          }

          if (childNode.HasOpenBinarySerializableMember) {
            sawOpenBinarySerializable = true;
          }

          if (graph.ChildrenByParent.TryGetValue(childKey, out var grandChildren)) {
            foreach (var grandChildKey in grandChildren) {
              queue.Enqueue(grandChildKey);
            }
          }
        }

        if (!used && !sawOpenBinarySerializable) {
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: node.TypeKey,
              TargetHasBinarySchema: node.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  DeferredValidator.EMIT_DEFERRED_NOT_USED_RULE.DiagnosticDescriptor,
                  node.Location.ToLocation(),
                  node.DisplayName,
                  deferredKey.FormatForValidatorArg())));
        }
      }
    }
  }
}

