using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.diagnostics;


namespace schema.binary.validators;

internal static class QueueGraphValidator {
  public static void Validate(
      SchemaGraphContext graph,
      ImmutableArray<SchemaGraphDiagnostic>.Builder diagnostics) {
    var nodesByKey = graph.NodesByKey;
    var reportedMissingQueues = new HashSet<(string TargetKey, string Queue)>();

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

      foreach (var queueKey in node.UsedQueues) {
        var canonicalQueueKey = queueKey.CanonicalKey;
        var maxUsedOrdinal = node.GetMaxUsedOrdinal(queueKey);
        var failingTargets = SchemaGraphContext.FindFailingRootsUpward(
            node.TypeKey,
            nodesByKey,
            serializableParentEdges,
            stopAtPositionOriginBoundary: true,
            isSelfSatisfied: current => ReferenceEquals(current, node) &&
                                        current.TryGetEmitOrdinal(queueKey, out var selfEmitOrd) &&
                                        selfEmitOrd > maxUsedOrdinal,
            isEdgeSatisfied: edge => nodesByKey.TryGetValue(edge.ParentKey, out var parentNode) &&
                                     parentNode.TryGetEmitOrdinal(queueKey, out var parentEmitOrd) &&
                                     parentEmitOrd > edge.MemberOrdinal);

        foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
          if (!reportedMissingQueues.Add((failingKey, canonicalQueueKey))) {
            continue;
          }

          var failingNode = nodesByKey[failingKey];
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: failingKey,
              TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  QueueValidator.MISSING_EMIT_QUEUE_RULE.DiagnosticDescriptor,
                  failingNode.Location.ToLocation(),
                  failingNode.DisplayName,
                  queueKey.FormatForValidatorArg(),
                  node.DisplayName)));
        }
      }
    }

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition || !node.IsSerializable) {
        continue;
      }

      foreach (var queueKey in node.EmitQueues) {
        if (!node.TryGetEmitOrdinal(queueKey, out var emitOrdinal)) {
          emitOrdinal = int.MaxValue;
        }

        if (node.ContainsUsedQueue(queueKey) &&
            node.GetMinUsedOrdinal(queueKey) < emitOrdinal) {
          continue;
        }

        var used = false;
        var sawOpenBinarySerializable = node.HasOpenBinarySerializableMember;
        var visited = new HashSet<string>(StringComparer.Ordinal) { node.TypeKey };
        var queue = new Queue<string>();

        foreach (var directChild in node.DirectChildren) {
          if (directChild.MemberOrdinal >= emitOrdinal ||
              !nodesByKey.TryGetValue(directChild.TargetTypeKey, out var targetNode)) {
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

          if (childNode.ContainsUsedQueue(queueKey)) {
            used = true;
            break;
          }

          if (childNode.ContainsEmitQueue(queueKey)) {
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
                  QueueValidator.EMIT_QUEUE_NOT_USED_RULE.DiagnosticDescriptor,
                  node.Location.ToLocation(),
                  node.DisplayName,
                  queueKey.FormatForValidatorArg())));
        }
      }
    }
  }
}
