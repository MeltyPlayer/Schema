using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.diagnostics;
using schema.util.generators;


namespace schema.binary.validators;

public readonly record struct SchemaChildRef(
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

public readonly record struct QueueSectionEntry(
    string QueueName,
    int MemberOrdinal);

public readonly record struct ScopeTrackingNodeSummary(
    string TypeKey,
    EquatableArray<string> DomainBaseAndInterfaceKeys,
    EquatableArray<string> ScopeTrackedTypeKeys);

public enum RwRoleKind {
  R_SEQUENCE_LENGTH,
  R_INNER_SEQUENCE_LENGTH,
  W_LENGTH_OF_SEQUENCE,
  R_BYTE_LENGTH,
  R_INNER_BYTE_LENGTH,
  W_BYTE_LENGTH_OF,
  R_STRING_LENGTH,
  W_LENGTH_OF_STRING,
  R_STRING_BYTE_LENGTH,
  W_STRING_BYTE_COUNT_OF,
  R_AT_POSITION,
  W_POINTER_TO,
  R_AT_POSITION_OR_NULL,
  W_POINTER_TO_OR_NULL,
  R_SCOPED_SIZE,
  W_SIZE_OF_MEMBER,
  R_POINTERS_TO_ELEMENTS,
  R_POINTERS_TO_ELEMENTS_OR_NULL,
  R_IF,
  W_HAS_VALUE,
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

public readonly struct SizeOfBasePositionScopeEntry(
    string memberName,
    LocationModel location) : IEquatable<SizeOfBasePositionScopeEntry> {
  public string MemberName { get; } = memberName;
  public LocationModel Location { get; } = location;

  // Intentionally excludes Location so unrelated line shifts don't invalidate caches.
  public bool Equals(SizeOfBasePositionScopeEntry other)
    => this.MemberName == other.MemberName;

  public override bool Equals(object? obj)
    => obj is SizeOfBasePositionScopeEntry other && this.Equals(other);

  public override int GetHashCode()
    => StringComparer.Ordinal.GetHashCode(this.MemberName ?? "");
}

public readonly record struct SchemaGraphDiagnostic(
    string TargetTypeKey,
    bool TargetHasBinarySchema,
    DiagnosticModel Diagnostic);

public sealed class SchemaTypeGraphNode : IEquatable<SchemaTypeGraphNode> {
  public required string TypeKey { get; init; }
  public required string DisplayName { get; init; }
  public LocationModel Location { get; init; } = LocationModel.None;
  public bool IsGenericDefinition { get; init; }
  public bool IsAbstractOrInterface { get; init; }
  public bool HasBinarySchemaAttribute { get; init; }
  public bool IsSerializable { get; init; }
  public bool NeedsRead { get; init; }
  public bool NeedsWrite { get; init; }
  public bool HasPositionOriginBoundary { get; init; }
  public bool HasOpenBinarySerializableMember { get; init; }
  public EquatableArray<string> EmitQueues { get; init; }
  public EquatableArray<string> UsedQueues { get; init; }
  public EquatableArray<QueueSectionEntry> EmitQueueEntries { get; init; }
  public EquatableArray<QueueSectionEntry> UsedQueueEntries { get; init; }
  public EquatableArray<string> ContainerProvidedKeys { get; init; }
  public EquatableArray<MemberProvideEntry> MemberProvides { get; init; }
  public EquatableArray<RequiredInjectEntry> RequiredInjects { get; init; }
  public EquatableArray<SchemaChildRef> DirectChildren { get; init; }
  public EquatableArray<string> DomainBaseAndInterfaceKeys { get; init; }
  public EquatableArray<RwRoleEntry> RwEntries { get; init; }
  public EquatableArray<string> DeferredMembers { get; init; }
  public EquatableArray<string> ScopeTrackedTypeKeys { get; init; }
  public EquatableArray<SizeOfBasePositionScopeEntry> SizeOfBasePositionScopeEntries { get; init; }

  public bool TryGetEmitOrdinal(string queueName, out int emitOrdinal) {
    foreach (var entry in this.EmitQueueEntries) {
      if (entry.QueueName == queueName) {
        emitOrdinal = entry.MemberOrdinal;
        return true;
      }
    }

    if (this.EmitQueues.Contains(queueName)) {
      emitOrdinal = int.MaxValue;
      return true;
    }

    emitOrdinal = -1;
    return false;
  }

  public int GetMaxUsedOrdinal(string queueName) {
    var maxOrd = -1;
    foreach (var entry in this.UsedQueueEntries) {
      if (entry.QueueName == queueName && entry.MemberOrdinal > maxOrd) {
        maxOrd = entry.MemberOrdinal;
      }
    }

    return maxOrd;
  }

  public int GetMinUsedOrdinal(string queueName) {
    var minOrd = int.MaxValue;
    foreach (var entry in this.UsedQueueEntries) {
      if (entry.QueueName == queueName && entry.MemberOrdinal < minOrd) {
        minOrd = entry.MemberOrdinal;
      }
    }

    return minOrd;
  }

  public bool Equals(SchemaTypeGraphNode? other) {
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
           this.HasPositionOriginBoundary == other.HasPositionOriginBoundary &&
           this.HasOpenBinarySerializableMember == other.HasOpenBinarySerializableMember &&
           this.EmitQueues.Equals(other.EmitQueues) &&
           this.UsedQueues.Equals(other.UsedQueues) &&
           this.EmitQueueEntries.Equals(other.EmitQueueEntries) &&
           this.UsedQueueEntries.Equals(other.UsedQueueEntries) &&
           this.ContainerProvidedKeys.Equals(other.ContainerProvidedKeys) &&
           this.MemberProvides.Equals(other.MemberProvides) &&
           this.RequiredInjects.Equals(other.RequiredInjects) &&
           this.DirectChildren.Equals(other.DirectChildren) &&
           this.DomainBaseAndInterfaceKeys.Equals(other.DomainBaseAndInterfaceKeys) &&
           this.RwEntries.Equals(other.RwEntries) &&
           this.DeferredMembers.Equals(other.DeferredMembers) &&
           this.ScopeTrackedTypeKeys.Equals(other.ScopeTrackedTypeKeys) &&
           this.SizeOfBasePositionScopeEntries.Equals(other.SizeOfBasePositionScopeEntries);
  }

  public override bool Equals(object? obj) => this.Equals(obj as SchemaTypeGraphNode);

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
      hash = hash * 31 + this.HasPositionOriginBoundary.GetHashCode();
      hash = hash * 31 + this.HasOpenBinarySerializableMember.GetHashCode();
      hash = hash * 31 + this.EmitQueues.GetHashCode();
      hash = hash * 31 + this.UsedQueues.GetHashCode();
      hash = hash * 31 + this.EmitQueueEntries.GetHashCode();
      hash = hash * 31 + this.UsedQueueEntries.GetHashCode();
      hash = hash * 31 + this.ContainerProvidedKeys.GetHashCode();
      hash = hash * 31 + this.MemberProvides.GetHashCode();
      hash = hash * 31 + this.RequiredInjects.GetHashCode();
      hash = hash * 31 + this.DirectChildren.GetHashCode();
      hash = hash * 31 + this.DomainBaseAndInterfaceKeys.GetHashCode();
      hash = hash * 31 + this.RwEntries.GetHashCode();
      hash = hash * 31 + this.DeferredMembers.GetHashCode();
      hash = hash * 31 + this.ScopeTrackedTypeKeys.GetHashCode();
      hash = hash * 31 + this.SizeOfBasePositionScopeEntries.GetHashCode();
      return hash;
    }
  }
}

internal readonly record struct ResolvedParentEdge(
    string ParentKey,
    int MemberOrdinal,
    HashSet<string> ProvidedKeys);

internal sealed class SchemaGraphContext {
  private static readonly Dictionary<string, List<string>> EMPTY_IMPLEMENTERS_ =
      new(StringComparer.Ordinal);
  private static readonly Dictionary<string, HashSet<string>> EMPTY_CHILDREN_ =
      new(StringComparer.Ordinal);
  private static readonly Dictionary<string, List<ResolvedParentEdge>> EMPTY_PARENT_EDGES_ =
      new(StringComparer.Ordinal);
  private static readonly HashSet<string> EMPTY_KEYS_ =
      new(StringComparer.Ordinal);

  public Dictionary<string, SchemaTypeGraphNode> NodesByKey { get; }
  public Dictionary<string, List<string>> ImplementersByBaseKey { get; }
  public Dictionary<string, HashSet<string>> ChildrenByParent { get; }
  public Dictionary<string, List<ResolvedParentEdge>> ParentEdgesByChild { get; }

  private SchemaGraphContext(
      Dictionary<string, SchemaTypeGraphNode> nodesByKey,
      Dictionary<string, List<string>> implementersByBaseKey,
      Dictionary<string, HashSet<string>> childrenByParent,
      Dictionary<string, List<ResolvedParentEdge>> parentEdgesByChild) {
    this.NodesByKey = nodesByKey;
    this.ImplementersByBaseKey = implementersByBaseKey;
    this.ChildrenByParent = childrenByParent;
    this.ParentEdgesByChild = parentEdgesByChild;
  }

  public static SchemaGraphContext Build(
      IReadOnlyList<SchemaTypeGraphNode> rawNodes,
      bool buildImplementers = true,
      bool buildParentEdges = true,
      bool includeProvidedKeysOnEdges = true) {
    var nodesByKey = new Dictionary<string, SchemaTypeGraphNode>(StringComparer.Ordinal);
    foreach (var node in rawNodes) {
      if (!nodesByKey.TryGetValue(node.TypeKey, out var existing) ||
          (existing.Location == LocationModel.None &&
           node.Location != LocationModel.None)) {
        nodesByKey[node.TypeKey] = node;
      }
    }

    var implementersByBaseKey = buildImplementers || buildParentEdges
        ? new Dictionary<string, List<string>>(StringComparer.Ordinal)
        : EMPTY_IMPLEMENTERS_;
    if (buildImplementers || buildParentEdges) {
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
    }

    if (!buildParentEdges) {
      return new SchemaGraphContext(
          nodesByKey,
          implementersByBaseKey,
          EMPTY_CHILDREN_,
          EMPTY_PARENT_EDGES_);
    }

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

        var edgeProvidedKeys = includeProvidedKeysOnEdges
            ? BuildEdgeProvidedKeys_(node, childRef.MemberOrdinal)
            : EMPTY_KEYS_;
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

    return new SchemaGraphContext(
        nodesByKey,
        implementersByBaseKey,
        childrenByParent,
        parentEdgesByChild);
  }

  public static HashSet<string> FindFailingRootsUpward(
      string startKey,
      IReadOnlyDictionary<string, SchemaTypeGraphNode> nodesByKey,
      IReadOnlyDictionary<string, List<ResolvedParentEdge>> parentEdgesByChild,
      bool stopAtPositionOriginBoundary,
      Func<SchemaTypeGraphNode, bool> isSelfSatisfied,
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

      if (stopAtPositionOriginBoundary && current.HasPositionOriginBoundary) {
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

  private static HashSet<string> BuildEdgeProvidedKeys_(
      SchemaTypeGraphNode parentNode,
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
}
