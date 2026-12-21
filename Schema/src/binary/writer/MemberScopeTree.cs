using System;
using System.Collections.Generic;

using schema.util.asserts;


namespace schema.binary;

internal sealed class MemberScopeTree {
  private const int LINEAR_SIBLING_THRESHOLD_ = 8;

  private struct ScopeNode {
    public int ParentNodeId;
    public int ParentContainerNodeId;
    public bool IsContainerScope;
    public string? Name;
    public int FirstChildId;
    public int LastChildId;
    public int NextSiblingId;
    public int NamedChildCount;
    public int ChildDictIndex;
    public WriterLabel StartLabel;
    public WriterLabel EndLabel;
    public int ElementLabelsIndex;
    public int AliasedTargetNodeId;
    public int AliasedSharedEntryId;
  }

  private readonly WriterLabelTable labels_;
  private readonly WriteContext owner_;
  private readonly List<ScopeNode> nodes_ = [];
  private readonly Stack<int> containerStack_ = new();
  private List<Dictionary<string, int>>? childDicts_;
  private List<List<WriterLabel>>? elementLabels_;
  private int currentNodeId_;

  public MemberScopeTree(
      WriterLabelTable labels,
      WriteContext owner) {
    this.labels_ = labels;
    this.owner_ = owner;
    this.InitRoot_();
  }

  public void Reset() {
    this.nodes_.Clear();
    this.containerStack_.Clear();
    this.childDicts_?.Clear();
    this.elementLabels_?.Clear();
    this.InitRoot_();
  }

  private void InitRoot_() {
    this.nodes_.Add(
        new ScopeNode {
            ParentNodeId = -1,
            ParentContainerNodeId = -1,
            IsContainerScope = true,
            Name = null,
            FirstChildId = -1,
            LastChildId = -1,
            NextSiblingId = -1,
            NamedChildCount = 0,
            ChildDictIndex = -1,
            StartLabel = WriterLabel.Invalid,
            EndLabel = WriterLabel.Invalid,
            ElementLabelsIndex = -1,
            AliasedTargetNodeId = -1,
            AliasedSharedEntryId = -1,
        });
    this.containerStack_.Push(0);
    this.currentNodeId_ = 0;
  }

  public int CurrentContainerNodeId => this.containerStack_.Peek();
  public int CurrentNodeId => this.currentNodeId_;

  public void PushCapturedScope(int containerNodeId, int memberNodeId) {
    this.containerStack_.Push(containerNodeId);
    this.currentNodeId_ = memberNodeId;
  }

  public void PopCapturedScope(int previousMemberNodeId) {
    this.containerStack_.Pop();
    this.currentNodeId_ = previousMemberNodeId;
  }

  public void PushContainerScope() {
    var parentContainerId = this.containerStack_.Peek();
    var nodeId = this.AddChild_(
        this.currentNodeId_,
        new ScopeNode {
            ParentContainerNodeId = parentContainerId,
            IsContainerScope = true,
            Name = null,
            FirstChildId = -1,
            LastChildId = -1,
            NextSiblingId = -1,
            NamedChildCount = 0,
            ChildDictIndex = -1,
            StartLabel = WriterLabel.Invalid,
            EndLabel = WriterLabel.Invalid,
            ElementLabelsIndex = -1,
            AliasedTargetNodeId = -1,
            AliasedSharedEntryId = -1,
        });
    this.owner_.SharedObjects?.TryAttachScopeNodeIfUnset(nodeId);
    this.containerStack_.Push(nodeId);
    this.currentNodeId_ = nodeId;
  }

  public int PopContainerScope() {
    Asserts.True(this.containerStack_.Count >= 2);
    var poppedContainerId = this.containerStack_.Pop();
    Asserts.Equal(poppedContainerId, this.currentNodeId_);
    this.currentNodeId_ = this.nodes_[poppedContainerId].ParentNodeId;
    return poppedContainerId;
  }

  public void MarkStartOfMember(string memberName, long absolutePosition) {
    var existingChildId =
        this.FindDirectNamedChild_(this.currentNodeId_, memberName);
    int childId;
    if (existingChildId >= 0) {
      childId = existingChildId;
    } else {
      childId = this.AddChild_(
          this.currentNodeId_,
          new ScopeNode {
              ParentContainerNodeId = this.containerStack_.Peek(),
              IsContainerScope = false,
              Name = memberName,
              FirstChildId = -1,
              LastChildId = -1,
              NextSiblingId = -1,
              NamedChildCount = 0,
              ChildDictIndex = -1,
              StartLabel = this.labels_.Create(),
              EndLabel = this.labels_.Create(),
              ElementLabelsIndex = -1,
              AliasedTargetNodeId = -1,
              AliasedSharedEntryId = -1,
          });
    }

    var childNode = this.nodes_[childId];
    if (!childNode.StartLabel.IsValid) {
      childNode.StartLabel = this.labels_.Create();
      this.nodes_[childId] = childNode;
    }
    if (!childNode.EndLabel.IsValid) {
      childNode.EndLabel = this.labels_.Create();
      this.nodes_[childId] = childNode;
    }

    this.labels_.Mark(childNode.StartLabel, absolutePosition);
    this.owner_.SharedObjects?.TryAttachScopeNodeIfUnset(childId);
    this.currentNodeId_ = childId;
  }

  public void MarkStartOfElement(int index, long absolutePosition) {
    Asserts.True(this.currentNodeId_ > 0);
    Asserts.True(index >= 0);
    var node = this.nodes_[this.currentNodeId_];
    Asserts.False(node.IsContainerScope);
    var lists = this.elementLabels_ ??= [];
    List<WriterLabel> list;
    if (node.ElementLabelsIndex < 0) {
      node.ElementLabelsIndex = lists.Count;
      list = [];
      lists.Add(list);
      this.nodes_[this.currentNodeId_] = node;
    } else {
      list = lists[node.ElementLabelsIndex];
    }

    while (list.Count <= index) {
      list.Add(WriterLabel.Invalid);
    }

    var label = list[index];
    if (!label.IsValid) {
      label = this.labels_.Create();
      list[index] = label;
    }

    this.labels_.Mark(label, absolutePosition);
  }

  public void MarkEndOfMember(long absolutePosition) {
    Asserts.True(this.currentNodeId_ > 0);
    var node = this.nodes_[this.currentNodeId_];
    Asserts.False(node.IsContainerScope);
    this.labels_.Mark(node.EndLabel, absolutePosition);
    this.currentNodeId_ = node.ParentNodeId;
  }

  public void MarkSharedMember(string memberName, SharedWriteHandle handle) {
    var sharedObjects = this.owner_.SharedObjects;
    var (startLabel, endLabel, scopeNodeId) =
        sharedObjects!.GetEntry(handle);
    this.AddChild_(
        this.currentNodeId_,
        new ScopeNode {
            ParentContainerNodeId = this.containerStack_.Peek(),
            IsContainerScope = false,
            Name = memberName,
            FirstChildId = -1,
            LastChildId = -1,
            NextSiblingId = -1,
            NamedChildCount = 0,
            ChildDictIndex = -1,
            StartLabel = startLabel,
            EndLabel = endLabel,
            ElementLabelsIndex = -1,
            AliasedTargetNodeId = scopeNodeId,
            AliasedSharedEntryId = handle.Id,
        });
  }

  public int ResolveContainerScope(int parentScopeHops) {
    var containerId = this.containerStack_.Peek();
    for (var i = 0; i < parentScopeHops; ++i) {
      var nextParent = this.nodes_[containerId].ParentContainerNodeId;
      if (nextParent < 0) {
        throw new InvalidOperationException(
            $"Cannot resolve {parentScopeHops} parent scope hop(s) from the current container scope.");
      }

      containerId = nextParent;
    }

    return containerId;
  }

  public (WriterLabel StartLabel, WriterLabel EndLabel) GetMemberLabels(
      int startContainerNodeId,
      string memberPath,
      int parentScopeHops) {
    var node = this.ResolveMemberNode_(
        startContainerNodeId,
        memberPath,
        parentScopeHops);
    return (node.StartLabel, node.EndLabel);
  }

  public WriterLabel GetMemberStartLabel(
      int startContainerNodeId,
      string memberPath,
      int parentScopeHops,
      int elementIndex = -1) {
    var node = this.ResolveMemberNode_(
        startContainerNodeId,
        memberPath,
        parentScopeHops);
    if (elementIndex < 0) {
      return node.StartLabel;
    }

    if (node.ElementLabelsIndex < 0 ||
        this.elementLabels_ == null ||
        elementIndex >= this.elementLabels_[node.ElementLabelsIndex].Count) {
      return WriterLabel.Invalid;
    }

    return this.elementLabels_[node.ElementLabelsIndex][elementIndex];
  }

  private ScopeNode ResolveMemberNode_(
      int startContainerNodeId,
      string memberPath,
      int parentScopeHops) {
    var currentId = startContainerNodeId;
    if (string.IsNullOrEmpty(memberPath)) {
      return this.nodes_[currentId];
    }

    var pathSpan = memberPath.AsSpan();
    while (!pathSpan.IsEmpty) {
      var dotIndex = pathSpan.IndexOf('.');
      ReadOnlySpan<char> segment;
      if (dotIndex < 0) {
        segment = pathSpan;
        pathSpan = ReadOnlySpan<char>.Empty;
      } else {
        segment = pathSpan.Slice(0, dotIndex);
        pathSpan = pathSpan.Slice(dotIndex + 1);
      }

      var currentNode = this.nodes_[currentId];
      if (currentNode.AliasedTargetNodeId >= 0) {
        currentId = currentNode.AliasedTargetNodeId;
      } else if (currentNode.AliasedSharedEntryId >= 0) {
        var targetNodeId =
            this.owner_.SharedObjects?.GetScopeNodeId(currentNode.AliasedSharedEntryId) ?? -1;
        if (targetNodeId >= 0) {
          currentId = targetNodeId;
        }
      }

      var matchedChildId =
          this.FindNamedDescendantInsideContainers_(currentId, segment);
      if (matchedChildId < 0) {
        throw new InvalidOperationException(
            $"Could not resolve member '{memberPath}' (missing segment '{segment.ToString()}' after {parentScopeHops} parent scope hop(s)).");
      }

      currentId = matchedChildId;
    }

    return this.nodes_[currentId];
  }

  private int FindNamedDescendantInsideContainers_(
      int nodeId,
      ReadOnlySpan<char> segment) {
    var parent = this.nodes_[nodeId];
    if (parent.ChildDictIndex >= 0) {
      var dict = this.childDicts_![parent.ChildDictIndex];
#if NET9_0_OR_GREATER
      if (dict.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(segment, out var dictMatch)) {
        return dictMatch;
      }
#else
      if (dict.TryGetValue(segment.ToString(), out var dictMatch)) {
        return dictMatch;
      }
#endif
    } else {
      var childId = parent.FirstChildId;
      while (childId >= 0) {
        var child = this.nodes_[childId];
        if (!child.IsContainerScope &&
            child.Name != null &&
            segment.Equals(child.Name.AsSpan(), StringComparison.Ordinal)) {
          return childId;
        }

        childId = child.NextSiblingId;
      }
    }

    // If the node wraps PushContainerScope() container(s), search inside them too.
    var containerChildId = parent.FirstChildId;
    while (containerChildId >= 0) {
      var child = this.nodes_[containerChildId];
      if (child.IsContainerScope) {
        var inner =
            this.FindNamedDescendantInsideContainers_(containerChildId, segment);
        if (inner >= 0) {
          return inner;
        }
      }

      containerChildId = child.NextSiblingId;
    }

    return -1;
  }

  private int FindDirectNamedChild_(int nodeId, string memberName) {
    var parent = this.nodes_[nodeId];
    if (parent.ChildDictIndex >= 0) {
      return this.childDicts_![parent.ChildDictIndex].TryGetValue(memberName, out var found)
          ? found
          : -1;
    }

    var childId = parent.FirstChildId;
    while (childId >= 0) {
      var child = this.nodes_[childId];
      if (!child.IsContainerScope &&
          string.Equals(child.Name, memberName, StringComparison.Ordinal)) {
        return childId;
      }

      childId = child.NextSiblingId;
    }

    return -1;
  }

  private int AddChild_(int parentId, ScopeNode child) {
    var childId = this.nodes_.Count;
    child.ParentNodeId = parentId;
    this.nodes_.Add(child);

    var parent = this.nodes_[parentId];
    if (parent.FirstChildId < 0) {
      parent.FirstChildId = childId;
      parent.LastChildId = childId;
    } else {
      var prevLast = this.nodes_[parent.LastChildId];
      prevLast.NextSiblingId = childId;
      this.nodes_[parent.LastChildId] = prevLast;
      parent.LastChildId = childId;
    }

    if (!child.IsContainerScope && child.Name != null) {
      ++parent.NamedChildCount;
      if (parent.ChildDictIndex >= 0) {
        this.childDicts_![parent.ChildDictIndex][child.Name] = childId;
      } else if (parent.NamedChildCount > LINEAR_SIBLING_THRESHOLD_) {
        var dicts = this.childDicts_ ??= new();
        var dict = new Dictionary<string, int>(parent.NamedChildCount, StringComparer.Ordinal);
        var scanId = parent.FirstChildId;
        while (scanId >= 0) {
          var scanNode = this.nodes_[scanId];
          if (!scanNode.IsContainerScope && scanNode.Name != null) {
            dict[scanNode.Name] = scanId;
          }
          scanId = scanNode.NextSiblingId;
        }
        parent.ChildDictIndex = dicts.Count;
        dicts.Add(dict);
      }
    }

    this.nodes_[parentId] = parent;
    return childId;
  }
}

