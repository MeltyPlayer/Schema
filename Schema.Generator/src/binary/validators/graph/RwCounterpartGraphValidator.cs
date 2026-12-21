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
            RwRoleKind.W_IS_NULL => (false, RwRoleKind.R_IF_NOT, "RIfNot"),
            RwRoleKind.W_HAS_VALUE_FLAG => (false, RwRoleKind.R_IF_FLAG, "RIfFlag"),
            RwRoleKind.W_IS_NULL_FLAG => (false, RwRoleKind.R_IF_NOT_FLAG, "RIfNotFlag"),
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

            var roleMatches =
                rev.Role == expectedRole ||
                (expectedRole == RwRoleKind.R_SEQUENCE_LENGTH &&
                 rev.Role == RwRoleKind.R_INNER_SEQUENCE_LENGTH) ||
                (expectedRole == RwRoleKind.R_BYTE_LENGTH &&
                 rev.Role == RwRoleKind.R_INNER_BYTE_LENGTH);
            if (rev.MemberName == entry.TargetMemberName &&
                roleMatches &&
                rev.IsTargetResolved &&
                rev.TargetMemberName == entry.MemberName &&
                (rev.TargetTypeKey == node.TypeKey ||
                 node.DomainBaseAndInterfaceKeys.Contains(rev.TargetTypeKey))) {
              hasMatchingReciprocal = true;
              break;
            }

            // Keyed write pointers ([WPointerToLabel*], [WPointerToDeferred*]) act as valid
            // write counterparts for [RAtPointer*] on the same pointer field with nullability parity.
            if (rev.MemberName == entry.TargetMemberName &&
                ((entry.Role == RwRoleKind.R_AT_POSITION &&
                  rev.Role is RwRoleKind.W_POINTER_TO_LABEL or RwRoleKind.W_POINTER_TO_DEFERRED) ||
                 (entry.Role == RwRoleKind.R_AT_POSITION_OR_NULL &&
                  rev.Role is RwRoleKind.W_POINTER_TO_LABEL_OR_NULL or RwRoleKind.W_POINTER_TO_DEFERRED_OR_NULL))) {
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

          if (!hasMatchingReciprocal &&
              MatchesParallelDerivedCount_(node, entry, candidate)) {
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

  private static bool MatchesParallelDerivedCount_(
      SchemaTypeGraphNode node,
      RwRoleEntry entry,
      SchemaTypeGraphNode candidate) {
    // Pattern:
    //   [WElementCountOf(nameof(Items))] count_ -> Items derives outer count from table_ -> [RElementCount(nameof(count_))] table_
    if (entry.Role == RwRoleKind.W_LENGTH_OF_SEQUENCE) {
      foreach (var itemLink in candidate.RwEntries) {
        if (itemLink.MemberName != entry.TargetMemberName ||
            !itemLink.IsTargetResolved ||
            itemLink.TargetTypeKey != candidate.TypeKey ||
            itemLink.Role is not (RwRoleKind.R_AT_POSITION
                                 or RwRoleKind.R_AT_POSITION_OR_NULL
                                 or RwRoleKind.R_STRING_LENGTH
                                 or RwRoleKind.R_STRING_BYTE_LENGTH
                                 or RwRoleKind.R_INNER_SEQUENCE_LENGTH
                                 or RwRoleKind.R_INNER_BYTE_LENGTH)) {
          continue;
        }

        foreach (var tableCount in candidate.RwEntries) {
          if (tableCount.MemberName == itemLink.TargetMemberName &&
              tableCount.Role == RwRoleKind.R_SEQUENCE_LENGTH &&
              tableCount.IsTargetResolved &&
              tableCount.TargetMemberName == entry.MemberName &&
              (tableCount.TargetTypeKey == node.TypeKey ||
               node.DomainBaseAndInterfaceKeys.Contains(tableCount.TargetTypeKey))) {
            return true;
          }
        }
      }
    }

    // Reciprocal on parallel table:
    //   [RElementCount(nameof(count_))] + [WCharCountOf/WPointerTo/WElementCountOf*(nameof(Items))] table_
    //   when count_ carries [WElementCountOf(nameof(Items))].
    if (entry.Role == RwRoleKind.R_SEQUENCE_LENGTH) {
      foreach (var parallelWrite in node.RwEntries) {
        if (parallelWrite.MemberName != entry.MemberName ||
            !parallelWrite.IsTargetResolved ||
            parallelWrite.Role is not (RwRoleKind.W_POINTER_TO
                                      or RwRoleKind.W_POINTER_TO_OR_NULL
                                      or RwRoleKind.W_LENGTH_OF_SEQUENCE
                                      or RwRoleKind.W_BYTE_LENGTH_OF
                                      or RwRoleKind.W_LENGTH_OF_STRING
                                      or RwRoleKind.W_STRING_BYTE_COUNT_OF)) {
          continue;
        }

        foreach (var countWrite in candidate.RwEntries) {
          if (countWrite.MemberName == entry.TargetMemberName &&
              countWrite.Role == RwRoleKind.W_LENGTH_OF_SEQUENCE &&
              countWrite.IsTargetResolved &&
              countWrite.TargetMemberName == parallelWrite.TargetMemberName &&
              countWrite.TargetTypeKey == parallelWrite.TargetTypeKey) {
            return true;
          }
        }
      }
    }

    return false;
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
