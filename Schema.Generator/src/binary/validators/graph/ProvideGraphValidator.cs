using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.diagnostics;


namespace schema.binary.validators;

internal static class ProvideGraphValidator {
  public static void Validate(
      SchemaGraphContext graph,
      ImmutableArray<SchemaGraphDiagnostic>.Builder diagnostics) {
    var nodesByKey = graph.NodesByKey;
    var reportedMissingProvides =
        new HashSet<(string RootKey, string RequiredTypeKey, string SourceKey, string MemberName)>();

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition) {
        continue;
      }

      foreach (var injectReq in node.RequiredInjects) {
        var failingTargets = SchemaGraphContext.FindFailingRootsUpward(
            node.TypeKey,
            nodesByKey,
            graph.ParentEdgesByChild,
            stopAtPositionOriginBoundary: false,
            isSelfSatisfied: current =>
                injectReq.AllowSelfProvide &&
                current.TypeKey == node.TypeKey &&
                (current.ContainerProvidedKeys.Contains(injectReq.RequiredTypeKey) ||
                 current.MemberProvides.Any(
                     mp => mp.MemberOrdinal < injectReq.MemberOrdinal &&
                           mp.ExportedKeys.Contains(injectReq.RequiredTypeKey))),
            isEdgeSatisfied: edge => edge.ProvidedKeys.Contains(injectReq.RequiredTypeKey));

        foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
          if (!reportedMissingProvides.Add(
                  (failingKey, injectReq.RequiredTypeKey, node.TypeKey, injectReq.MemberName))) {
            continue;
          }

          var failingNode = nodesByKey[failingKey];
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: failingKey,
              TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor,
                  failingNode.Location.ToLocation(),
                  failingNode.DisplayName,
                  injectReq.DisplayTypeName,
                  injectReq.MemberName,
                  node.DisplayName)));
        }
      }
    }
  }
}
