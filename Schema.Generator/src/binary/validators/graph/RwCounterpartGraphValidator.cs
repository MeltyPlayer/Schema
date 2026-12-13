using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.diagnostics;


namespace schema.binary.validators;

internal static class RwCounterpartGraphValidator {
  public static void Validate(
      SchemaGraphContext graph,
      ImmutableArray<SchemaGraphDiagnostic>.Builder diagnostics) {
    var nodesByKey = graph.NodesByKey;
    var implementersByBaseKey = graph.ImplementersByBaseKey;

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface ||
          node.IsGenericDefinition ||
          !node.HasBinarySchemaAttribute ||
          !node.NeedsRead ||
          !node.NeedsWrite) {
        continue;
      }

      foreach (var entry in node.RwEntries) {
        if (entry.Role == RwRoleKind.R_POINTERS_TO_ELEMENTS) {
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: node.TypeKey,
              TargetHasBinarySchema: true,
              Diagnostic: DiagnosticModel.Create(
                  RwCounterpartValidator
                      .R_POINTERS_TO_ELEMENTS_NOT_ALLOWED_ON_CONVERTIBLE_RULE
                      .DiagnosticDescriptor,
                  entry.Location.ToLocation(),
                  entry.MemberName,
                  "RPointersToElements",
                  node.DisplayName,
                  "PointersToElements")));
          continue;
        }

        if (entry.Role == RwRoleKind.R_POINTERS_TO_ELEMENTS_OR_NULL) {
          diagnostics.Add(new SchemaGraphDiagnostic(
              TargetTypeKey: node.TypeKey,
              TargetHasBinarySchema: true,
              Diagnostic: DiagnosticModel.Create(
                  RwCounterpartValidator
                      .R_POINTERS_TO_ELEMENTS_NOT_ALLOWED_ON_CONVERTIBLE_RULE
                      .DiagnosticDescriptor,
                  entry.Location.ToLocation(),
                  entry.MemberName,
                  "RPointersToElementsOrNull",
                  node.DisplayName,
                  "PointersToElementsOrNull")));
          continue;
        }

        if (entry.Role == RwRoleKind.W_SIZE_OF_MEMBER ||
            entry.IsViaInject ||
            entry.IsTargetReadOnlyOrIgnored ||
            !entry.IsTargetResolved) {
          continue;
        }

        var (isReadSide, expectedRole, expectedAttrName) = entry.Role switch {
            RwRoleKind.R_SEQUENCE_LENGTH => (true, RwRoleKind.W_LENGTH_OF_SEQUENCE, "WElementCountOf"),
            RwRoleKind.W_LENGTH_OF_SEQUENCE => (false, RwRoleKind.R_SEQUENCE_LENGTH, "RElementCount"),
            RwRoleKind.R_BYTE_LENGTH => (true, RwRoleKind.W_BYTE_LENGTH_OF, "WSequenceByteCountOf"),
            RwRoleKind.W_BYTE_LENGTH_OF => (false, RwRoleKind.R_BYTE_LENGTH, "RSequenceByteCount"),
            RwRoleKind.R_STRING_LENGTH => (true, RwRoleKind.W_LENGTH_OF_STRING, "WCharCountOf"),
            RwRoleKind.W_LENGTH_OF_STRING => (false, RwRoleKind.R_STRING_LENGTH, "RCharCount"),
            RwRoleKind.R_STRING_BYTE_LENGTH => (true, RwRoleKind.W_STRING_BYTE_COUNT_OF, "WStringByteCountOf"),
            RwRoleKind.W_STRING_BYTE_COUNT_OF => (false, RwRoleKind.R_STRING_BYTE_LENGTH, "RStringByteCount"),
            RwRoleKind.R_AT_POSITION => (true, RwRoleKind.W_POINTER_TO, "WPointerTo"),
            RwRoleKind.W_POINTER_TO => (false, RwRoleKind.R_AT_POSITION, "RAtPointer"),
            RwRoleKind.R_AT_POSITION_OR_NULL => (true, RwRoleKind.W_POINTER_TO_OR_NULL, "WPointerToOrNull"),
            RwRoleKind.W_POINTER_TO_OR_NULL => (false, RwRoleKind.R_AT_POSITION_OR_NULL, "RAtPointerOrNull"),
            RwRoleKind.R_SCOPED_SIZE => (true, RwRoleKind.W_SIZE_OF_MEMBER, "WSizeOfMember"),
            RwRoleKind.W_HAS_VALUE => (false, RwRoleKind.R_IF, "RIf"),
            _ => default,
        };

        if (expectedAttrName == null) {
          continue;
        }

        var targetCandidates = new List<SchemaTypeGraphNode>();
        if (nodesByKey.TryGetValue(entry.TargetTypeKey, out var directTarget)) {
          if (directTarget.IsAbstractOrInterface &&
              implementersByBaseKey.TryGetValue(entry.TargetTypeKey, out var implKeys)) {
            foreach (var implKey in implKeys) {
              if (nodesByKey.TryGetValue(implKey, out var implNode)) {
                targetCandidates.Add(implNode);
              }
            }
          } else {
            targetCandidates.Add(directTarget);
          }
        }

        if (targetCandidates.Count == 0) {
          continue;
        }

        var hasGeneratedSideOnTarget = false;
        var hasMatchingReciprocal = false;
        foreach (var candidate in targetCandidates) {
          var targetGeneratesReciprocalSide = isReadSide
              ? candidate.HasBinarySchemaAttribute && candidate.NeedsWrite
              : candidate.HasBinarySchemaAttribute && candidate.NeedsRead;
          if (!targetGeneratesReciprocalSide) {
            continue;
          }

          if (isReadSide &&
              entry.TargetTypeKey != node.TypeKey &&
              entry.Role is RwRoleKind.R_SEQUENCE_LENGTH
                        or RwRoleKind.R_BYTE_LENGTH
                        or RwRoleKind.R_STRING_LENGTH
                        or RwRoleKind.R_SCOPED_SIZE &&
              ParentHoldsChildMultipleOrNullable_(candidate, node.TypeKey)) {
            hasMatchingReciprocal = true;
            break;
          }

          hasGeneratedSideOnTarget = true;
          var targetHasPositionAttr = false;
          foreach (var rev in candidate.RwEntries) {
            if (rev.MemberName == entry.TargetMemberName &&
                rev.Role is RwRoleKind.R_AT_POSITION
                         or RwRoleKind.R_AT_POSITION_OR_NULL) {
              targetHasPositionAttr = true;
            }

            if (rev.MemberName == entry.TargetMemberName &&
                rev.Role == expectedRole &&
                rev.IsTargetResolved &&
                rev.TargetMemberName == entry.MemberName &&
                (rev.TargetTypeKey == node.TypeKey ||
                 node.DomainBaseAndInterfaceKeys.Contains(rev.TargetTypeKey))) {
              hasMatchingReciprocal = true;
              break;
            }
          }

          if (!hasMatchingReciprocal &&
              entry.Role == RwRoleKind.W_POINTER_TO &&
              !targetHasPositionAttr &&
              !candidate.DeferredMembers.Contains(entry.TargetMemberName)) {
            hasMatchingReciprocal = true;
          }

          if (hasMatchingReciprocal) {
            break;
          }
        }

        if (!hasGeneratedSideOnTarget || hasMatchingReciprocal) {
          continue;
        }

        var descriptor = isReadSide
            ? RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor
            : RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor;
        diagnostics.Add(new SchemaGraphDiagnostic(
            TargetTypeKey: node.TypeKey,
            TargetHasBinarySchema: true,
            Diagnostic: DiagnosticModel.Create(
                descriptor,
                entry.Location.ToLocation(),
                entry.MemberName,
                entry.AttributeDisplayName,
                node.DisplayName,
                entry.TargetMemberName,
                expectedAttrName)));
      }
    }
  }

  private static bool ParentHoldsChildMultipleOrNullable_(
      SchemaTypeGraphNode parentNode,
      string childTypeKey) {
    var count = 0;
    foreach (var childRef in parentNode.DirectChildren) {
      if (childRef.TargetTypeKey == childTypeKey) {
        if (childRef.IsMultipleOrNullable) {
          return true;
        }
        count++;
      }
    }

    return count > 1;
  }
}
