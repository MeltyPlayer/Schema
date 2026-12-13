using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.diagnostics;


namespace schema.binary.validators;

internal static class BasePositionScopeGraphValidator {
  public static void Validate(
      SchemaGraphContext graph,
      ImmutableArray<SchemaGraphDiagnostic>.Builder diagnostics) {
    var nodesByKey = graph.NodesByKey;
    var reported =
        new HashSet<(string FailingKey, string SourceKey, string MemberName)>();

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
          node.SizeOfBasePositionScopeEntries.Count == 0) {
        continue;
      }

      var failingTargets = SchemaGraphContext.FindFailingRootsUpward(
          node.TypeKey,
          nodesByKey,
          serializableParentEdges,
          stopAtPositionOriginBoundary: false,
          isSelfSatisfied: current => current.HasPositionOriginBoundary,
          isEdgeSatisfied: edge =>
              nodesByKey.TryGetValue(edge.ParentKey, out var parentNode) &&
              parentNode.HasPositionOriginBoundary);

      foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
        var failingNode = nodesByKey[failingKey];
        foreach (var entry in node.SizeOfBasePositionScopeEntries) {
          if (!reported.Add((failingKey, node.TypeKey, entry.MemberName))) {
            continue;
          }

          var reportLoc = failingKey == node.TypeKey
              ? entry.Location.ToLocation()
              : failingNode.Location.ToLocation();
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: failingKey,
              TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator
                      .MISSING_BASE_POSITION_SCOPE_FOR_WSIZE_RULE
                      .DiagnosticDescriptor,
                  reportLoc,
                  failingNode.DisplayName,
                  entry.MemberName,
                  node.DisplayName)));
        }
      }
    }
  }
}

