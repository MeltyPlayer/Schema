using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.util;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.validators;

public readonly record struct SectionChildRef(
    string TargetTypeKey,
    bool IsUnionCaseExplicit,
    int MemberOrdinal = 0,
    bool IsMultipleOrNullable = false);

public readonly record struct MemberProvideEntry(
    int MemberOrdinal,
    EquatableArray<string> ExportedKeys);

public readonly record struct RequiredInjectEntry(
    string RequiredTypeKey,
    string MemberName,
    string DisplayTypeName,
    bool AllowSelfProvide = false,
    int MemberOrdinal = 0);

public enum RwRoleKind {
  R_SEQUENCE_LENGTH,
  W_LENGTH_OF_SEQUENCE,
  R_STRING_LENGTH,
  W_LENGTH_OF_STRING,
  R_AT_POSITION,
  W_POINTER_TO,
  R_AT_POSITION_OR_NULL,
  W_POINTER_TO_OR_NULL,
  R_SCOPED_SIZE,
  W_SIZE_OF_MEMBER,
  R_POINTERS_TO_ELEMENTS,
  R_POINTERS_TO_ELEMENTS_OR_NULL,
}

public sealed class RwRoleEntry : IEquatable<RwRoleEntry> {
  public required string MemberName { get; init; }
  public required RwRoleKind Role { get; init; }
  public required string AttributeDisplayName { get; init; }
  public required bool IsTargetResolved { get; init; }
  public required bool IsViaInject { get; init; }
  public required bool IsTargetReadOnlyOrIgnored { get; init; }
  public required string TargetTypeKey { get; init; }
  public required string TargetMemberName { get; init; }
  public LocationModel Location { get; init; } = LocationModel.None;

  public bool Equals(RwRoleEntry? other) {
    if (ReferenceEquals(this, other)) {
      return true;
    }

    if (other is null) {
      return false;
    }

    return this.MemberName == other.MemberName &&
           this.Role == other.Role &&
           this.AttributeDisplayName == other.AttributeDisplayName &&
           this.IsTargetResolved == other.IsTargetResolved &&
           this.IsViaInject == other.IsViaInject &&
           this.IsTargetReadOnlyOrIgnored == other.IsTargetReadOnlyOrIgnored &&
           this.TargetTypeKey == other.TargetTypeKey &&
           this.TargetMemberName == other.TargetMemberName;
  }

  public override bool Equals(object? obj) => this.Equals(obj as RwRoleEntry);

  public override int GetHashCode() {
    unchecked {
      var hash = 17;
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.MemberName);
      hash = hash * 31 + (int) this.Role;
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.AttributeDisplayName);
      hash = hash * 31 + this.IsTargetResolved.GetHashCode();
      hash = hash * 31 + this.IsViaInject.GetHashCode();
      hash = hash * 31 + this.IsTargetReadOnlyOrIgnored.GetHashCode();
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.TargetTypeKey);
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.TargetMemberName);
      return hash;
    }
  }
}

public readonly record struct SectionGraphDiagnostic(
    string TargetTypeKey,
    bool TargetHasBinarySchema,
    DiagnosticModel Diagnostic);

public sealed class SectionGraphNode : IEquatable<SectionGraphNode> {
  public required string TypeKey { get; init; }
  public required string DisplayName { get; init; }
  public LocationModel Location { get; init; } = LocationModel.None;
  public bool IsGenericDefinition { get; init; }
  public bool IsAbstractOrInterface { get; init; }
  public bool HasBinarySchemaAttribute { get; init; }
  public bool IsSerializable { get; init; }
  public bool NeedsRead { get; init; }
  public bool NeedsWrite { get; init; }
  public bool HasLocalSpaceBoundary { get; init; }
  public bool HasOpenBinarySerializableMember { get; init; }
  public EquatableArray<string> EmitSections { get; init; }
  public EquatableArray<string> UsedSections { get; init; }
  public EquatableArray<string> ContainerProvidedKeys { get; init; }
  public EquatableArray<MemberProvideEntry> MemberProvides { get; init; }
  public EquatableArray<RequiredInjectEntry> RequiredInjects { get; init; }
  public EquatableArray<SectionChildRef> DirectChildren { get; init; }
  public EquatableArray<string> DomainBaseAndInterfaceKeys { get; init; }
  public EquatableArray<RwRoleEntry> RwEntries { get; init; }
  public EquatableArray<string> DeferredMembers { get; init; }

  public bool Equals(SectionGraphNode? other) {
    if (ReferenceEquals(this, other)) {
      return true;
    }

    if (other is null) {
      return false;
    }

    // Intentionally excludes Location so unrelated line shifts don't invalidate caches.
    return this.TypeKey == other.TypeKey &&
           this.DisplayName == other.DisplayName &&
           this.IsGenericDefinition == other.IsGenericDefinition &&
           this.IsAbstractOrInterface == other.IsAbstractOrInterface &&
           this.HasBinarySchemaAttribute == other.HasBinarySchemaAttribute &&
           this.IsSerializable == other.IsSerializable &&
           this.NeedsRead == other.NeedsRead &&
           this.NeedsWrite == other.NeedsWrite &&
           this.HasLocalSpaceBoundary == other.HasLocalSpaceBoundary &&
           this.HasOpenBinarySerializableMember == other.HasOpenBinarySerializableMember &&
           this.EmitSections.Equals(other.EmitSections) &&
           this.UsedSections.Equals(other.UsedSections) &&
           this.ContainerProvidedKeys.Equals(other.ContainerProvidedKeys) &&
           this.MemberProvides.Equals(other.MemberProvides) &&
           this.RequiredInjects.Equals(other.RequiredInjects) &&
           this.DirectChildren.Equals(other.DirectChildren) &&
           this.DomainBaseAndInterfaceKeys.Equals(other.DomainBaseAndInterfaceKeys) &&
           this.RwEntries.Equals(other.RwEntries) &&
           this.DeferredMembers.Equals(other.DeferredMembers);
  }

  public override bool Equals(object? obj) => this.Equals(obj as SectionGraphNode);

  public override int GetHashCode() {
    unchecked {
      var hash = 17;
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.TypeKey);
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.DisplayName);
      hash = hash * 31 + this.IsGenericDefinition.GetHashCode();
      hash = hash * 31 + this.IsAbstractOrInterface.GetHashCode();
      hash = hash * 31 + this.HasBinarySchemaAttribute.GetHashCode();
      hash = hash * 31 + this.IsSerializable.GetHashCode();
      hash = hash * 31 + this.NeedsRead.GetHashCode();
      hash = hash * 31 + this.NeedsWrite.GetHashCode();
      hash = hash * 31 + this.HasLocalSpaceBoundary.GetHashCode();
      hash = hash * 31 + this.HasOpenBinarySerializableMember.GetHashCode();
      hash = hash * 31 + this.EmitSections.GetHashCode();
      hash = hash * 31 + this.UsedSections.GetHashCode();
      hash = hash * 31 + this.ContainerProvidedKeys.GetHashCode();
      hash = hash * 31 + this.MemberProvides.GetHashCode();
      hash = hash * 31 + this.RequiredInjects.GetHashCode();
      hash = hash * 31 + this.DirectChildren.GetHashCode();
      hash = hash * 31 + this.DomainBaseAndInterfaceKeys.GetHashCode();
      hash = hash * 31 + this.RwEntries.GetHashCode();
      hash = hash * 31 + this.DeferredMembers.GetHashCode();
      return hash;
    }
  }
}

public static class SectionGraphAnalyzer {
  private readonly record struct ResolvedParentEdge(
      string ParentKey,
      int MemberOrdinal,
      HashSet<string> ProvidedKeys);

  static SectionGraphAnalyzer() {
    // Ensure Rule descriptors on ValidatorManager are initialized.
    _ = ValidatorManager.AllDiagnosticDescriptors;
  }

  public static ImmutableArray<SectionGraphNode> ExtractFromTypeDeclaration(
      TypeDeclarationSyntax typeSyntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel) {
    if (!IsCanonicalTypeDeclaration_(typeSymbol, typeSyntax)) {
      return ImmutableArray<SectionGraphNode>.Empty;
    }

    if (!IsRelevantType_(typeSymbol)) {
      return ImmutableArray<SectionGraphNode>.Empty;
    }

    var results = ImmutableArray.CreateBuilder<SectionGraphNode>();
    var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    ExtractRecursive_(typeSymbol, semanticModel.Compilation, visited, results);
    return results.ToImmutable();
  }

  public static ImmutableArray<SectionGraphNode> ExtractNodesFromCompilation(
      Compilation compilation) {
    var results = ImmutableArray.CreateBuilder<SectionGraphNode>();
    var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    var seenDeclared = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

    foreach (var tree in compilation.SyntaxTrees) {
      var semanticModel = compilation.GetSemanticModel(tree);
      foreach (var typeDecl in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()) {
        if (semanticModel.GetDeclaredSymbol(typeDecl) is not INamedTypeSymbol symbol ||
            !seenDeclared.Add(symbol)) {
          continue;
        }

        if (!IsRelevantType_(symbol)) {
          continue;
        }

        ExtractRecursive_(symbol, compilation, visited, results);
      }
    }

    return results.ToImmutable();
  }

  public static ImmutableArray<SectionGraphDiagnostic> Validate(
      IReadOnlyList<SectionGraphNode> rawNodes) {
    if (rawNodes.Count == 0) {
      return ImmutableArray<SectionGraphDiagnostic>.Empty;
    }

    var nodesByKey = new Dictionary<string, SectionGraphNode>(StringComparer.Ordinal);
    foreach (var node in rawNodes) {
      if (!nodesByKey.TryGetValue(node.TypeKey, out var existing) ||
          (existing.Location == LocationModel.None &&
           node.Location != LocationModel.None)) {
        nodesByKey[node.TypeKey] = node;
      }
    }

    // Index concrete implementers/subclasses per domain interface/base class.
    var implementersByBaseKey =
        new Dictionary<string, List<string>>(StringComparer.Ordinal);
    foreach (var node in nodesByKey.Values) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition) {
        continue;
      }

      foreach (var baseKey in node.DomainBaseAndInterfaceKeys) {
        if (!implementersByBaseKey.TryGetValue(baseKey, out var list)) {
          list = [];
          implementersByBaseKey[baseKey] = list;
        }

        list.Add(node.TypeKey);
      }
    }

    // Build concrete-only directed graph: parentKey -> childKeys & childKey -> parentEdges.
    var childrenByParent =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
    var parentEdgesByChild =
        new Dictionary<string, List<ResolvedParentEdge>>(StringComparer.Ordinal);

    foreach (var node in nodesByKey.Values) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition) {
        continue;
      }

      var resolvedChildren = new HashSet<string>(StringComparer.Ordinal);
      foreach (var childRef in node.DirectChildren) {
        if (!nodesByKey.TryGetValue(childRef.TargetTypeKey, out var targetNode)) {
          continue;
        }

        var edgeProvidedKeys = BuildEdgeProvidedKeys_(node, childRef.MemberOrdinal);
        void AddResolvedChild(string childKey) {
          resolvedChildren.Add(childKey);
          if (!parentEdgesByChild.TryGetValue(childKey, out var edgeList)) {
            edgeList = [];
            parentEdgesByChild[childKey] = edgeList;
          }

          edgeList.Add(new ResolvedParentEdge(
              node.TypeKey,
              childRef.MemberOrdinal,
              edgeProvidedKeys));
        }

        if (!targetNode.IsAbstractOrInterface && !targetNode.IsGenericDefinition) {
          AddResolvedChild(targetNode.TypeKey);
        } else if (!childRef.IsUnionCaseExplicit &&
                   implementersByBaseKey.TryGetValue(targetNode.TypeKey, out var implKeys)) {
          foreach (var implKey in implKeys) {
            AddResolvedChild(implKey);
          }
        }
      }

      childrenByParent[node.TypeKey] = resolvedChildren;
    }

    var diagnostics = ImmutableArray.CreateBuilder<SectionGraphDiagnostic>();
    var reportedMissingSections = new HashSet<(string TargetKey, string Section)>();
    var reportedMissingProvides =
        new HashSet<(string RootKey, string RequiredTypeKey, string SourceKey, string MemberName)>();

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition) {
        continue;
      }

      // Upward section validation: stop at local space boundaries or roots.
      if (node.IsSerializable) {
        foreach (var sectionName in node.UsedSections) {
          var failingTargets = FindFailingRootsUpward_(
              node.TypeKey,
              nodesByKey,
              parentEdgesByChild,
              stopAtLocalSpaceBoundary: true,
              isSelfSatisfied: current => current.EmitSections.Contains(sectionName),
              isEdgeSatisfied: _ => false);

          foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
            if (!reportedMissingSections.Add((failingKey, sectionName))) {
              continue;
            }

            var failingNode = nodesByKey[failingKey];
            diagnostics.Add(new SectionGraphDiagnostic(
                TargetTypeKey: failingKey,
                TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
                Diagnostic: DiagnosticModel.Create(
                    SectionValidator.MISSING_EMIT_SECTION_RULE.DiagnosticDescriptor,
                    failingNode.Location.ToLocation(),
                    failingNode.DisplayName,
                    sectionName,
                    node.DisplayName)));
          }
        }
      }

      // Upward [Inject] validation: cross local space boundaries until reaching a parent [Provide]
      // (container-level or prior-sibling member-level) or failing at root / cycle.
      foreach (var injectReq in node.RequiredInjects) {
        var failingTargets = FindFailingRootsUpward_(
            node.TypeKey,
            nodesByKey,
            parentEdgesByChild,
            stopAtLocalSpaceBoundary: false,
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
          diagnostics.Add(new SectionGraphDiagnostic(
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

    // Downward section validation: every [WEmitQueueAtEnd("X")] must be used by itself or a reachable
    // descendant within the same position scope (not shadowed by an inner WEmitQueueAtEnd("X")).
    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition || !node.IsSerializable) {
        continue;
      }

      foreach (var sectionName in node.EmitSections) {
        if (node.UsedSections.Contains(sectionName)) {
          continue;
        }

        var used = false;
        var sawOpenBinarySerializable = node.HasOpenBinarySerializableMember;
        var visited = new HashSet<string>(StringComparer.Ordinal) { node.TypeKey };
        var queue = new Queue<string>();

        if (childrenByParent.TryGetValue(node.TypeKey, out var directChildren)) {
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
          // Local space boundaries isolate sections completely.
          if (childNode.HasLocalSpaceBoundary) {
            continue;
          }

          if (childNode.UsedSections.Contains(sectionName)) {
            used = true;
            break;
          }

          // An inner emitter shadows this section for its own subtree.
          if (childNode.EmitSections.Contains(sectionName)) {
            continue;
          }

          if (childNode.HasOpenBinarySerializableMember) {
            sawOpenBinarySerializable = true;
          }

          if (childrenByParent.TryGetValue(childKey, out var grandChildren)) {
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
                  SectionValidator.EMIT_SECTION_NOT_USED_RULE.DiagnosticDescriptor,
                  node.Location.ToLocation(),
                  node.DisplayName,
                  sectionName)));
        }
      }
    }

    ValidateRwCounterparts_(nodesByKey, implementersByBaseKey, diagnostics);

    return diagnostics.ToImmutable();
  }

  private static void ValidateRwCounterparts_(
      Dictionary<string, SectionGraphNode> nodesByKey,
      Dictionary<string, List<string>> implementersByBaseKey,
      ImmutableArray<SectionGraphDiagnostic>.Builder diagnostics) {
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
          diagnostics.Add(new SectionGraphDiagnostic(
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
          diagnostics.Add(new SectionGraphDiagnostic(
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
            RwRoleKind.R_SEQUENCE_LENGTH => (true, RwRoleKind.W_LENGTH_OF_SEQUENCE, "WLengthOfSequence"),
            RwRoleKind.W_LENGTH_OF_SEQUENCE => (false, RwRoleKind.R_SEQUENCE_LENGTH, "RSequenceLength"),
            RwRoleKind.R_STRING_LENGTH => (true, RwRoleKind.W_LENGTH_OF_STRING, "WLengthOfString"),
            RwRoleKind.W_LENGTH_OF_STRING => (false, RwRoleKind.R_STRING_LENGTH, "RStringLength"),
            RwRoleKind.R_AT_POSITION => (true, RwRoleKind.W_POINTER_TO, "WPointerTo"),
            RwRoleKind.W_POINTER_TO => (false, RwRoleKind.R_AT_POSITION, "RAtPosition"),
            RwRoleKind.R_AT_POSITION_OR_NULL => (true, RwRoleKind.W_POINTER_TO_OR_NULL, "WPointerToOrNull"),
            RwRoleKind.W_POINTER_TO_OR_NULL => (false, RwRoleKind.R_AT_POSITION_OR_NULL, "RAtPositionOrNull"),
            RwRoleKind.R_SCOPED_SIZE => (true, RwRoleKind.W_SIZE_OF_MEMBER, "WSizeOfMember"),
            _ => default,
        };

        if (expectedAttrName == null) {
          continue;
        }

        var targetCandidates = new List<SectionGraphNode>();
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

        // Skip requirement only if the target container itself opted out via manual Read/Write,
        // or when a child's read-only length/size references an ancestor holding nullable/sequence children.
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

          // Non-null [WPointerTo] targeting a sequential inline member (not deferred via
          // [WDeferToQueue] and not using [RAtPosition]) stays read/write consistent.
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
        diagnostics.Add(new SectionGraphDiagnostic(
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

  private static HashSet<string> BuildEdgeProvidedKeys_(
      SectionGraphNode parentNode,
      int childMemberOrdinal) {
    var keys = new HashSet<string>(
        parentNode.ContainerProvidedKeys,
        StringComparer.Ordinal);
    foreach (var memberProvide in parentNode.MemberProvides) {
      if (memberProvide.MemberOrdinal < childMemberOrdinal) {
        foreach (var k in memberProvide.ExportedKeys) {
          keys.Add(k);
        }
      }
    }

    return keys;
  }

  private static HashSet<string> FindFailingRootsUpward_(
      string startKey,
      IReadOnlyDictionary<string, SectionGraphNode> nodesByKey,
      IReadOnlyDictionary<string, List<ResolvedParentEdge>> parentEdgesByChild,
      bool stopAtLocalSpaceBoundary,
      Func<SectionGraphNode, bool> isSelfSatisfied,
      Func<ResolvedParentEdge, bool> isEdgeSatisfied) {
    var failingTargets = new HashSet<string>(StringComparer.Ordinal);
    var activeNodes = new HashSet<string>(StringComparer.Ordinal);
    var visited = new HashSet<string>(StringComparer.Ordinal);
    var unsatisfiedEdges =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
    var hasExternalExit = new HashSet<string>(StringComparer.Ordinal);

    var bfs = new Queue<string>();
    visited.Add(startKey);
    bfs.Enqueue(startKey);

    while (bfs.Count > 0) {
      var currentKey = bfs.Dequeue();
      var current = nodesByKey[currentKey];
      if (isSelfSatisfied(current)) {
        hasExternalExit.Add(currentKey);
        continue;
      }

      if (stopAtLocalSpaceBoundary && current.HasLocalSpaceBoundary) {
        failingTargets.Add(currentKey);
        hasExternalExit.Add(currentKey);
        continue;
      }

      if (!parentEdgesByChild.TryGetValue(currentKey, out var incomingEdges) ||
          incomingEdges.Count == 0) {
        failingTargets.Add(currentKey);
        hasExternalExit.Add(currentKey);
        continue;
      }

      activeNodes.Add(currentKey);
      if (!unsatisfiedEdges.TryGetValue(currentKey, out var targets)) {
        targets = new HashSet<string>(StringComparer.Ordinal);
        unsatisfiedEdges[currentKey] = targets;
      }

      foreach (var edge in incomingEdges) {
        if (isEdgeSatisfied(edge)) {
          hasExternalExit.Add(currentKey);
          continue;
        }

        targets.Add(edge.ParentKey);
        if (visited.Add(edge.ParentKey)) {
          bfs.Enqueue(edge.ParentKey);
        }
      }
    }

    // Any cycle (SCC with >1 node or a self-loop) that has zero satisfied exits,
    // zero root/boundary failures, and zero edges leaving the SCC has no valid
    // ancestor anywhere in the hierarchy and must fail.
    var index = 0;
    var indices = new Dictionary<string, int>(StringComparer.Ordinal);
    var lowlink = new Dictionary<string, int>(StringComparer.Ordinal);
    var stack = new Stack<string>();
    var onStack = new HashSet<string>(StringComparer.Ordinal);

    void StrongConnect(string v) {
      indices[v] = index;
      lowlink[v] = index;
      index++;
      stack.Push(v);
      onStack.Add(v);

      if (unsatisfiedEdges.TryGetValue(v, out var nextKeys)) {
        foreach (var w in nextKeys) {
          if (!activeNodes.Contains(w)) {
            continue;
          }

          if (!indices.ContainsKey(w)) {
            StrongConnect(w);
            if (lowlink[w] < lowlink[v]) {
              lowlink[v] = lowlink[w];
            }
          } else if (onStack.Contains(w)) {
            if (indices[w] < lowlink[v]) {
              lowlink[v] = indices[w];
            }
          }
        }
      }

      if (lowlink[v] == indices[v]) {
        var scc = new List<string>();
        while (true) {
          var w = stack.Pop();
          onStack.Remove(w);
          scc.Add(w);
          if (w == v) {
            break;
          }
        }

        var isCycle = scc.Count > 1 ||
                      (unsatisfiedEdges.TryGetValue(v, out var selfEdges) &&
                       selfEdges.Contains(v));
        if (!isCycle) {
          return;
        }

        var sccSet = new HashSet<string>(scc, StringComparer.Ordinal);
        var escapes = false;
        foreach (var u in scc) {
          if (hasExternalExit.Contains(u)) {
            escapes = true;
            break;
          }

          if (unsatisfiedEdges.TryGetValue(u, out var outs)) {
            foreach (var dst in outs) {
              if (!sccSet.Contains(dst)) {
                escapes = true;
                break;
              }
            }
          }

          if (escapes) {
            break;
          }
        }

        if (!escapes) {
          failingTargets.Add(
              sccSet.Contains(startKey)
                  ? startKey
                  : scc.OrderBy(k => k, StringComparer.Ordinal).First());
        }
      }
    }

    foreach (var v in activeNodes.OrderBy(k => k, StringComparer.Ordinal)) {
      if (!indices.ContainsKey(v)) {
        StrongConnect(v);
      }
    }

    return failingTargets;
  }

  private static bool IsCanonicalTypeDeclaration_(
      INamedTypeSymbol symbol,
      TypeDeclarationSyntax syntax) {
    foreach (var syntaxRef in symbol.DeclaringSyntaxReferences) {
      if (syntaxRef.SyntaxTree == syntax.SyntaxTree &&
          syntaxRef.Span == syntax.Span) {
        return true;
      }

      // First declaring syntax reference wins.
      return false;
    }

    return false;
  }

  private static bool IsRelevantType_(INamedTypeSymbol symbol)
    => HasAttributeByType_(symbol, typeof(BinarySchemaAttribute)) ||
       ImplementsBinarySerializable_(symbol) ||
       ImplementsBinaryDeserializable_(symbol);

  private static void ExtractRecursive_(
      INamedTypeSymbol symbol,
      Compilation compilation,
      HashSet<INamedTypeSymbol> visited,
      ImmutableArray<SectionGraphNode>.Builder results) {
    if (!visited.Add(symbol)) {
      return;
    }

    var isGenericDef =
        symbol.IsGenericType &&
        symbol.TypeParameters.Length > 0 &&
        SymbolEqualityComparer.Default.Equals(symbol, symbol.ConstructedFrom);
    var isAbstractOrInterface =
        symbol.TypeKind == TypeKind.Interface || symbol.IsAbstract;
    var hasBinarySchemaAttr =
        HasAttributeByType_(symbol, typeof(BinarySchemaAttribute));
    var isSerializable = ImplementsBinarySerializable_(symbol);
    var needsRead =
        hasBinarySchemaAttr &&
        ImplementsBinaryDeserializable_(symbol) &&
        symbol.MemberNames.All(m => m != "Read");
    var needsWrite =
        hasBinarySchemaAttr &&
        ImplementsBinarySerializable_(symbol) &&
        symbol.MemberNames.All(m => m != "Write");

    var emitSections = new List<string>();
    var usedSections = new List<string>();
    var containerProvidedKeys = new HashSet<string>(StringComparer.Ordinal);
    var memberProvides = new List<MemberProvideEntry>();
    var requiredInjects = new List<RequiredInjectEntry>();
    var rwEntries = new List<RwRoleEntry>();
    var deferredMembers = new HashSet<string>(StringComparer.Ordinal);
    var hasLocalSpaceBoundary =
        HasAttributeByType_(symbol, typeof(PositionScopeAttribute));

    foreach (var attrData in symbol.GetAttributes()) {
      if (attrData.AttributeClass?.IsType<WEmitQueueAtEndAttribute>() == true &&
          attrData.ConstructorArguments.Length >= 1 &&
          attrData.ConstructorArguments[0].Value is string name &&
          !string.IsNullOrWhiteSpace(name) &&
          !emitSections.Contains(name)) {
        emitSections.Add(name);
      }
    }

    foreach (var exportedType in ProvideValidator.GetProvideExportedTypes_(symbol)) {
      CollectExportedKeys_(exportedType ?? symbol, containerProvidedKeys);
    }

    var children = new List<SectionChildRef>();
    var childSet = new HashSet<SectionChildRef>();
    var hasOpenBinarySerializableMember = false;
    var extraTypesToExtract = new List<INamedTypeSymbol>();

    var isChild = IsChildType_(symbol);
    var memberOrdinal = 0;
    foreach (var member in symbol.GetInstanceMembers()) {
      if (member is IMethodSymbol methodSymbol) {
        if (IsReadOrReadLogicMethod_(methodSymbol) ||
            IsWriteOrWriteLogicMethod_(methodSymbol)) {
          var methodOrdinal = memberOrdinal++;
          ScanMethodInvocations_(
              methodSymbol,
              methodOrdinal,
              compilation,
              ref hasLocalSpaceBoundary,
              usedSections,
              emitSections,
              containerProvidedKeys,
              requiredInjects);
        }
        continue;
      }

      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }

      var currentOrdinal = memberOrdinal++;
      var memberType = member switch {
          IFieldSymbol field => field.Type,
          IPropertySymbol prop => prop.Type,
          _ => null,
      };

      // Check [Provide] before skipping [Ignore] so computed [Ignore] [Provide] members
      // export to subsequent sibling members and their descendants.
      var memberProvideKeys = new HashSet<string>(StringComparer.Ordinal);
      foreach (var exportedType in ProvideValidator.GetProvideExportedTypes_(member)) {
        var targetProvideType = exportedType ?? memberType;
        if (targetProvideType != null) {
          CollectExportedKeys_(targetProvideType, memberProvideKeys);
        }
      }

      if (memberProvideKeys.Count > 0) {
        memberProvides.Add(new MemberProvideEntry(
            currentOrdinal,
            memberProvideKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray()));
      }

      if (HasAttributeByType_(member, typeof(InjectAttribute))) {
        if (memberType != null &&
            !IsInjectOptionalNullable_(memberType, out var unwrappedInjectType)) {
          requiredInjects.Add(new RequiredInjectEntry(
              GetTypeKey_(unwrappedInjectType),
              member.Name,
              unwrappedInjectType.Name));
        }
        continue;
      }

      if (HasAttributeByType_(member, typeof(IgnoreAttribute))) {
        continue;
      }

      if (isChild &&
          member.Name == nameof(IChildOf<IBinaryConvertible>.Parent)) {
        continue;
      }

      var memberUnionCases = new List<ITypeSymbol>();
      foreach (var attrData in member.GetAttributes()) {
        if (attrData.AttributeClass?.IsType<WDeferToQueueAttribute>() == true) {
          deferredMembers.Add(member.Name);
          if (attrData.ConstructorArguments.Length >= 1 &&
              attrData.ConstructorArguments[0].Value is string secName &&
              !string.IsNullOrWhiteSpace(secName)) {
            if (!usedSections.Contains(secName)) {
              usedSections.Add(secName);
            }
          }
        } else if (attrData.AttributeClass?.IsType<WPointerToAttribute>() == true ||
                   attrData.AttributeClass?.IsType<WPointerToOrNullAttribute>() == true ||
                   attrData.AttributeClass?.IsType<PointersToElementsAttribute>() == true ||
                   attrData.AttributeClass?.IsType<PointersToElementsOrNullAttribute>() == true) {
          foreach (var namedArg in attrData.NamedArguments) {
            if (namedArg.Key == nameof(IWPointerToAttribute.BaseQueue) &&
                namedArg.Value.Value is string baseSecName &&
                !string.IsNullOrWhiteSpace(baseSecName) &&
                !usedSections.Contains(baseSecName)) {
              usedSections.Add(baseSecName);
            }
          }
        } else if (attrData.AttributeClass?.IsType<UnionCaseAttribute>() == true &&
                   attrData.ConstructorArguments.Length == 2 &&
                   attrData.ConstructorArguments[1].Value is ITypeSymbol unionTarget) {
          memberUnionCases.Add(unionTarget);
        }

        if (hasBinarySchemaAttr && !isAbstractOrInterface && !isGenericDef) {
          CollectRwRoleEntry_(symbol, member, attrData, rwEntries);
        }
      }

      if (memberUnionCases.Count > 0) {
        foreach (var caseType in memberUnionCases) {
          CollectTypeReferences_(
              caseType,
              isUnionCaseExplicit: true,
              currentOrdinal,
              childSet,
              children,
              ref hasOpenBinarySerializableMember,
              extraTypesToExtract);
        }
      } else if (memberType != null) {
        CollectTypeReferences_(
            memberType,
            isUnionCaseExplicit: false,
            currentOrdinal,
            childSet,
            children,
            ref hasOpenBinarySerializableMember,
            extraTypesToExtract);
      }
    }

    var domainBaseKeys = new List<string>();
    if (!isAbstractOrInterface && !isGenericDef) {
      CollectExportedKeys_(symbol, domainBaseKeys, includeSelf: false);
    }

    results.Add(new SectionGraphNode {
        TypeKey = GetTypeKey_(symbol),
        DisplayName = symbol.Name,
        Location = LocationModel.FromLocation(symbol.Locations.FirstOrDefault()),
        IsGenericDefinition = isGenericDef,
        IsAbstractOrInterface = isAbstractOrInterface,
        HasBinarySchemaAttribute = hasBinarySchemaAttr,
        IsSerializable = isSerializable,
        NeedsRead = needsRead,
        NeedsWrite = needsWrite,
        HasLocalSpaceBoundary = hasLocalSpaceBoundary,
        HasOpenBinarySerializableMember = hasOpenBinarySerializableMember,
        EmitSections = emitSections.ToEquatableArray(),
        UsedSections = usedSections.ToEquatableArray(),
        ContainerProvidedKeys =
            containerProvidedKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray(),
        MemberProvides = memberProvides.ToEquatableArray(),
        RequiredInjects = requiredInjects.ToEquatableArray(),
        DirectChildren = children.ToEquatableArray(),
        DomainBaseAndInterfaceKeys =
            domainBaseKeys.Distinct(StringComparer.Ordinal).ToEquatableArray(),
        RwEntries = rwEntries.ToEquatableArray(),
        DeferredMembers = deferredMembers.OrderBy(m => m, StringComparer.Ordinal).ToEquatableArray(),
    });

    foreach (var extra in extraTypesToExtract) {
      ExtractRecursive_(extra, compilation, visited, results);
    }
  }

  private static bool IsInjectOptionalNullable_(
      ITypeSymbol typeSymbol,
      out ITypeSymbol unwrappedType) {
    if (typeSymbol is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValue) {
      unwrappedType = nullableValue.TypeArguments[0];
      return true;
    }

    if (typeSymbol.NullableAnnotation == NullableAnnotation.Annotated) {
      unwrappedType = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
      return true;
    }

    unwrappedType = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    return false;
  }

  private static void CollectExportedKeys_(
      ITypeSymbol typeSymbol,
      ICollection<string> target,
      bool includeSelf = true) {
    var unwrapped = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    if (unwrapped is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValue) {
      unwrapped = nullableValue.TypeArguments[0];
    }

    if (includeSelf && !IsMarkerInterfaceOrObjectSymbol_(unwrapped)) {
      target.Add(GetTypeKey_(unwrapped));
    }

    foreach (var iface in unwrapped.AllInterfaces) {
      if (!IsMarkerInterfaceOrObject_(iface)) {
        target.Add(GetTypeKey_(iface));
      }
    }

    var baseType = unwrapped.BaseType;
    while (baseType != null && !IsMarkerInterfaceOrObject_(baseType)) {
      target.Add(GetTypeKey_(baseType));
      baseType = baseType.BaseType;
    }
  }

  private static bool ParentHoldsChildMultipleOrNullable_(
      SectionGraphNode parentNode,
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

  private static void CollectTypeReferences_(
      ITypeSymbol typeSymbol,
      bool isUnionCaseExplicit,
      int memberOrdinal,
      HashSet<SectionChildRef> childSet,
      List<SectionChildRef> children,
      ref bool hasOpenBinarySerializableMember,
      List<INamedTypeSymbol> extraTypesToExtract,
      bool isMultipleOrNullable = false) {
    if (typeSymbol.TypeKind == TypeKind.TypeParameter) {
      return;
    }

    if (typeSymbol is IArrayTypeSymbol arrayType) {
      CollectTypeReferences_(
          arrayType.ElementType,
          isUnionCaseExplicit,
          memberOrdinal,
          childSet,
          children,
          ref hasOpenBinarySerializableMember,
          extraTypesToExtract,
          isMultipleOrNullable: true);
      return;
    }

    if (typeSymbol is not INamedTypeSymbol namedType) {
      return;
    }

    if (namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
        namedType.TypeArguments.Length == 1) {
      CollectTypeReferences_(
          namedType.TypeArguments[0],
          isUnionCaseExplicit,
          memberOrdinal,
          childSet,
          children,
          ref hasOpenBinarySerializableMember,
          extraTypesToExtract,
          isMultipleOrNullable: true);
      return;
    }

    var unwrapped = (INamedTypeSymbol) namedType.WithNullableAnnotation(
        NullableAnnotation.None);
    var memberIsNullableOrCollection =
        isMultipleOrNullable ||
        isUnionCaseExplicit ||
        namedType.NullableAnnotation == NullableAnnotation.Annotated ||
        unwrapped.AllInterfaces.Any(
            i => i.IsGenericType &&
                 i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);

    if (IsMarkerInterfaceOrObject_(unwrapped)) {
      if (ImplementsBinarySerializable_(unwrapped)) {
        hasOpenBinarySerializableMember = true;
      }
    } else if (IsRelevantType_(unwrapped)) {
      var isOpenGeneric =
          unwrapped.IsGenericType &&
          unwrapped.TypeArguments.Any(a => a.TypeKind == TypeKind.TypeParameter);
      if (!isOpenGeneric) {
        var childRef = new SectionChildRef(
            GetTypeKey_(unwrapped),
            isUnionCaseExplicit,
            memberOrdinal,
            memberIsNullableOrCollection);
        if (childSet.Add(childRef)) {
          children.Add(childRef);
        }

        // Expand constructed generic or referenced IBinary/BinarySchema types.
        if (unwrapped.IsGenericType || unwrapped.DeclaringSyntaxReferences.Length == 0) {
          extraTypesToExtract.Add(unwrapped);
        }
      }
    }

    foreach (var typeArg in unwrapped.TypeArguments) {
      CollectTypeReferences_(
          typeArg,
          isUnionCaseExplicit: false,
          memberOrdinal,
          childSet,
          children,
          ref hasOpenBinarySerializableMember,
          extraTypesToExtract,
          isMultipleOrNullable: memberIsNullableOrCollection);
    }
  }

  private static void ScanMethodInvocations_(
      IMethodSymbol methodSymbol,
      int methodOrdinal,
      Compilation compilation,
      ref bool hasLocalSpaceBoundary,
      List<string> usedSections,
      List<string> emitSections,
      HashSet<string> containerProvidedKeys,
      List<RequiredInjectEntry> requiredInjects) {
    foreach (var syntaxRef in methodSymbol.DeclaringSyntaxReferences) {
      var syntax = syntaxRef.GetSyntax();
      if (!compilation.SyntaxTrees.Contains(syntax.SyntaxTree)) {
        continue;
      }

      var semanticModel = compilation.GetSemanticModel(syntax.SyntaxTree);
      foreach (var invocation in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
        var invokedMethod = semanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        if (invokedMethod == null ||
            !IsReaderWriterOrProvidedType_(invokedMethod.ContainingType)) {
          continue;
        }

        switch (invokedMethod.Name) {
          case nameof(IPositionScopeStack.PushPositionScope): {
            hasLocalSpaceBoundary = true;
            break;
          }
          case nameof(IBinaryWriter.DeferToQueue): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName) &&
                !usedSections.Contains(secName)) {
              usedSections.Add(secName);
            }
            break;
          }
          case nameof(IBinaryWriter.PopAndEmitQueueScope): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName) &&
                !emitSections.Contains(secName)) {
              emitSections.Add(secName);
            }
            break;
          }
          case nameof(IProvidedStack.PushProvided): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 1) {
              ITypeSymbol? provideType = null;
              if (args.Count >= 2 &&
                  args[1].Expression is TypeOfExpressionSyntax typeOfExpr) {
                provideType = semanticModel.GetTypeInfo(typeOfExpr.Type).Type;
              }
              provideType ??= semanticModel.GetTypeInfo(args[0].Expression).Type;
              if (provideType != null) {
                CollectExportedKeys_(provideType, containerProvidedKeys);
              }
            }
            break;
          }
          case nameof(IProvidedStack.GetProvided): {
            if (invokedMethod.TypeArguments.Length == 1) {
              var reqType = invokedMethod.TypeArguments[0].WithNullableAnnotation(
                  NullableAnnotation.None);
              requiredInjects.Add(new RequiredInjectEntry(
                  GetTypeKey_(reqType),
                  methodSymbol.Name,
                  reqType.Name,
                  AllowSelfProvide: true,
                  MemberOrdinal: methodOrdinal));
            }
            break;
          }
        }
      }
    }
  }

  private static bool IsReadOrReadLogicMethod_(IMethodSymbol methodSymbol) {
    if (HasAttributeByType_(methodSymbol, typeof(ReadLogicAttribute))) {
      return true;
    }

    return methodSymbol.Name == nameof(IBinaryDeserializable.Read) &&
           methodSymbol.Parameters.Length == 1 &&
           methodSymbol.Parameters[0].Type.IsType<IBinaryReader>();
  }

  private static bool IsWriteOrWriteLogicMethod_(IMethodSymbol methodSymbol) {
    if (HasAttributeByType_(methodSymbol, typeof(WriteLogicAttribute))) {
      return true;
    }

    return methodSymbol.Name == nameof(IBinarySerializable.Write) &&
           methodSymbol.Parameters.Length == 1 &&
           methodSymbol.Parameters[0].Type.IsType<IBinaryWriter>();
  }

  private static bool IsReaderWriterOrProvidedType_(INamedTypeSymbol? type)
    => type != null &&
       (type.IsType<IBinaryReader>() ||
        type.IsType<IBinaryWriter>() ||
        type.IsType<ITopLevelBinaryWriter>() ||
        type.IsType<IPositionScopeStack>() ||
        type.IsType<IProvidedStack>() ||
        type.Name is "SchemaBinaryReader" or "SchemaBinaryWriter");

  private static bool ImplementsBinarySerializable_(ITypeSymbol symbol)
    => symbol.IsType<IBinarySerializable>() ||
       symbol.AllInterfaces.Any(i => i.IsType<IBinarySerializable>());

  private static bool ImplementsBinaryDeserializable_(ITypeSymbol symbol)
    => symbol.IsType<IBinaryDeserializable>() ||
       symbol.AllInterfaces.Any(i => i.IsType<IBinaryDeserializable>());

  private static bool IsChildType_(ITypeSymbol symbol)
    => symbol.AllInterfaces.Any(
        i => i.IsGenericType && i.OriginalDefinition.IsType(typeof(IChildOf<>)));

  private static bool IsMarkerInterfaceOrObjectSymbol_(ITypeSymbol symbol)
    => symbol is INamedTypeSymbol named && IsMarkerInterfaceOrObject_(named);

  private static bool IsMarkerInterfaceOrObject_(INamedTypeSymbol symbol)
    => symbol.SpecialType == SpecialType.System_Object ||
       symbol.TypeKind == TypeKind.Struct && symbol.SpecialType == SpecialType.System_ValueType ||
       symbol.IsType<IBinary>() ||
       symbol.IsType<IBinarySerializable>() ||
       symbol.IsType<IBinaryDeserializable>() ||
       symbol.IsType<IBinaryConvertible>() ||
       (symbol.SpecialType == SpecialType.System_ValueType);

  private static bool HasAttributeByType_(ISymbol symbol, Type attributeType) {
    var fullName = attributeType.FullName;
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() == fullName ||
          attr.AttributeClass?.IsType(attributeType) == true) {
        return true;
      }
    }

    return false;
  }

  private static void CollectRwRoleEntry_(
      INamedTypeSymbol containerSymbol,
      ISymbol memberSymbol,
      AttributeData attrData,
      List<RwRoleEntry> target) {
    var attrClass = attrData.AttributeClass;
    if (attrClass == null) {
      return;
    }

    RwRoleKind? role = null;
    string attrDisplayName;
    if (attrClass.IsType<RSequenceLengthAttribute>()) {
      role = RwRoleKind.R_SEQUENCE_LENGTH;
      attrDisplayName = "RSequenceLength";
    } else if (attrClass.IsType<WLengthOfSequenceAttribute>()) {
      role = RwRoleKind.W_LENGTH_OF_SEQUENCE;
      attrDisplayName = "WLengthOfSequence";
    } else if (attrClass.IsType<RStringLengthAttribute>()) {
      role = RwRoleKind.R_STRING_LENGTH;
      attrDisplayName = "RStringLength";
    } else if (attrClass.IsType<WLengthOfStringAttribute>()) {
      role = RwRoleKind.W_LENGTH_OF_STRING;
      attrDisplayName = "WLengthOfString";
    } else if (attrClass.IsType<RAtPositionAttribute>()) {
      role = RwRoleKind.R_AT_POSITION;
      attrDisplayName = "RAtPosition";
    } else if (attrClass.IsType<WPointerToAttribute>()) {
      role = RwRoleKind.W_POINTER_TO;
      attrDisplayName = "WPointerTo";
    } else if (attrClass.IsType<RAtPositionOrNullAttribute>()) {
      role = RwRoleKind.R_AT_POSITION_OR_NULL;
      attrDisplayName = "RAtPositionOrNull";
    } else if (attrClass.IsType<WPointerToOrNullAttribute>()) {
      role = RwRoleKind.W_POINTER_TO_OR_NULL;
      attrDisplayName = "WPointerToOrNull";
    } else if (attrClass.IsType<RScopedSizeAttribute>()) {
      role = RwRoleKind.R_SCOPED_SIZE;
      attrDisplayName = "RScopedSize";
    } else if (attrClass.IsType<WSizeOfMemberAttribute>()) {
      role = RwRoleKind.W_SIZE_OF_MEMBER;
      attrDisplayName = "WSizeOfMember";
    } else if (attrClass.IsType<RPointersToElementsAttribute>()) {
      role = RwRoleKind.R_POINTERS_TO_ELEMENTS;
      attrDisplayName = "RPointersToElements";
    } else if (attrClass.IsType<RPointersToElementsOrNullAttribute>()) {
      role = RwRoleKind.R_POINTERS_TO_ELEMENTS_OR_NULL;
      attrDisplayName = "RPointersToElementsOrNull";
    } else {
      return;
    }

    var memberLoc = LocationModel.FromLocation(
        attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
        memberSymbol.Locations.FirstOrDefault());

    if (role is RwRoleKind.R_POINTERS_TO_ELEMENTS
            or RwRoleKind.R_POINTERS_TO_ELEMENTS_OR_NULL) {
      target.Add(new RwRoleEntry {
          MemberName = memberSymbol.Name,
          Role = role.Value,
          AttributeDisplayName = attrDisplayName,
          IsTargetResolved = false,
          IsViaInject = false,
          IsTargetReadOnlyOrIgnored = false,
          TargetTypeKey = "",
          TargetMemberName = "",
          Location = memberLoc,
      });
      return;
    }

    var targetPath = GetFirstStringMemberPathArg_(containerSymbol, attrData);
    if (string.IsNullOrWhiteSpace(targetPath)) {
      return;
    }

    ResolveMemberPathForRw_(
        containerSymbol,
        targetPath!,
        out var resolved,
        out var isViaInject,
        out var isTargetReadOnlyOrIgnored,
        out var targetTypeKey,
        out var targetMemberName);

    target.Add(new RwRoleEntry {
        MemberName = memberSymbol.Name,
        Role = role.Value,
        AttributeDisplayName = attrDisplayName,
        IsTargetResolved = resolved,
        IsViaInject = isViaInject,
        IsTargetReadOnlyOrIgnored = isTargetReadOnlyOrIgnored,
        TargetTypeKey = targetTypeKey,
        TargetMemberName = targetMemberName,
        Location = memberLoc,
    });
  }

  private static string? GetFirstStringMemberPathArg_(
      INamedTypeSymbol containerSymbol,
      AttributeData attrData) {
    if (attrData.ConstructorArguments.Length == 0 ||
        attrData.ConstructorArguments[0].Value is not string rawString) {
      return null;
    }

    if (attrData.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax attrSyntax &&
        attrSyntax.ArgumentList?.Arguments is { Count: > 0 } argList) {
      var firstParamName = attrData.AttributeConstructor?.Parameters.FirstOrDefault()?.Name;
      var matchingArg =
          (firstParamName != null
              ? argList.FirstOrDefault(a => a.NameColon?.Name.Identifier.ValueText == firstParamName)
              : null) ??
          argList.FirstOrDefault(a => a.NameColon == null && a.NameEquals == null);
      if (matchingArg?.Expression is InvocationExpressionSyntax {
              Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }
          } invocation) {
        return NameofUtil.GetChainedAccessFromCallerArgumentExpression(
            containerSymbol,
            invocation.ToString());
      }
    }

    return rawString;
  }

  private static void ResolveMemberPathForRw_(
      INamedTypeSymbol containerSymbol,
      string path,
      out bool resolved,
      out bool isViaInject,
      out bool isTargetReadOnlyOrIgnored,
      out string targetTypeKey,
      out string targetMemberName) {
    resolved = false;
    isViaInject = false;
    isTargetReadOnlyOrIgnored = false;
    targetTypeKey = "";
    targetMemberName = "";

    var currentType = containerSymbol;
    var segments = path.Split('.');
    for (var i = 0; i < segments.Length; ++i) {
      var seg = segments[i];
      ISymbol? foundMember = null;
      foreach (var m in currentType.GetInstanceMembers()) {
        if (m is (IFieldSymbol or IPropertySymbol) && m.Name == seg) {
          foundMember = m;
        }
      }

      if (foundMember == null) {
        return;
      }

      if (HasAttributeByType_(foundMember, typeof(InjectAttribute))) {
        resolved = true;
        isViaInject = true;
        return;
      }

      var memberType = foundMember switch {
          IFieldSymbol f => f.Type,
          IPropertySymbol p => p.Type,
          _ => null,
      };
      if (memberType == null) {
        return;
      }

      if (i == segments.Length - 1) {
        resolved = true;
        isTargetReadOnlyOrIgnored =
            HasAttributeByType_(foundMember, typeof(IgnoreAttribute)) ||
            foundMember switch {
                IFieldSymbol f => f.IsReadOnly,
                IPropertySymbol p => p.SetMethod is null or { IsInitOnly: true },
                _ => false,
            };
        targetTypeKey = GetTypeKey_(currentType);
        targetMemberName = foundMember.Name;
        return;
      }

      var unwrapped = memberType.WithNullableAnnotation(NullableAnnotation.None);
      if (unwrapped is not INamedTypeSymbol nextNamed) {
        return;
      }

      currentType = nextNamed;
    }
  }

  public static string GetTypeKey_(ITypeSymbol symbol)
    => symbol.WithNullableAnnotation(NullableAnnotation.None)
             .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
