using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.diagnostics;


namespace schema.binary.validators;

internal static class QueueGraphValidator {
  public static void Validate(
      SchemaGraphContext graph,
      ImmutableArray<SectionGraphDiagnostic>.Builder diagnostics) {
    var nodesByKey = graph.NodesByKey;
    var reportedMissingQueues = new HashSet<(string TargetKey, string Queue)>();

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition || !node.IsSerializable) {
        continue;
      }

      foreach (var queueName in node.UsedSections) {
        var failingTargets = SchemaGraphContext.FindFailingRootsUpward(
            node.TypeKey,
            nodesByKey,
            graph.ParentEdgesByChild,
            stopAtLocalSpaceBoundary: true,
            isSelfSatisfied: current => current.EmitSections.Contains(queueName),
            isEdgeSatisfied: _ => false);

        foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
          if (!reportedMissingQueues.Add((failingKey, queueName))) {
            continue;
          }

          var failingNode = nodesByKey[failingKey];
          diagnostics.Add(new SectionGraphDiagnostic(
              TargetTypeKey: failingKey,
              TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  QueueValidator.MISSING_EMIT_QUEUE_RULE.DiagnosticDescriptor,
                  failingNode.Location.ToLocation(),
                  failingNode.DisplayName,
                  queueName,
                  node.DisplayName)));
        }
      }
    }

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition || !node.IsSerializable) {
        continue;
      }

      foreach (var queueName in node.EmitSections) {
        if (node.UsedSections.Contains(queueName)) {
          continue;
        }

        var used = false;
        var sawOpenBinarySerializable = node.HasOpenBinarySerializableMember;
        var visited = new HashSet<string>(StringComparer.Ordinal) { node.TypeKey };
        var queue = new Queue<string>();

        if (graph.ChildrenByParent.TryGetValue(node.TypeKey, out var directChildren)) {
          foreach (var childKey in directChildren) {
            queue.Enqueue(childKey);
          }
        }

        while (queue.Count > 0 && !used) {
          var childKey = queue.Dequeue();
          if (!visited.Add(childKey)) {
            continue;
          }

          var childNode = nodesByKey[childKey];
          if (childNode.HasLocalSpaceBoundary) {
            continue;
          }

          if (childNode.UsedSections.Contains(queueName)) {
            used = true;
            break;
          }

          if (childNode.EmitSections.Contains(queueName)) {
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
          diagnostics.Add(new SectionGraphDiagnostic(
              TargetTypeKey: node.TypeKey,
              TargetHasBinarySchema: node.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  QueueValidator.EMIT_QUEUE_NOT_USED_RULE.DiagnosticDescriptor,
                  node.Location.ToLocation(),
                  node.DisplayName,
                  queueName)));
        }
      }
    }
  }
}
