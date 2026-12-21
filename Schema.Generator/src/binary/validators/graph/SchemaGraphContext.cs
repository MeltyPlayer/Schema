using System;
using System.Collections.Generic;
using System.Linq;


namespace schema.binary.validators;

internal readonly record struct ResolvedParentEdge(
    string ParentKey,
    int MemberOrdinal,
    HashSet<string> ProvidedKeys);

/// <summary>
/// Resolved schema type graph plus Tarjan SCC reachability queries used by cross-type validators.
/// </summary>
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
          (existing.Location == util.diagnostics.LocationModel.None &&
           node.Location != util.diagnostics.LocationModel.None)) {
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

