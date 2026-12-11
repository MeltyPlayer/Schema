using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

using schema.binary.io;
using schema.util.asserts;


namespace schema.binary;

internal sealed class WriteContext {
  private sealed class ObjectReferenceEqualityComparer : IEqualityComparer<object> {
    public static ObjectReferenceEqualityComparer Instance { get; } = new();

    public new bool Equals(object? x, object? y) => object.ReferenceEquals(x, y);

    public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
  }

  private struct SharedWriteEntry {
    public WriterLabel StartLabel;
    public WriterLabel EndLabel;
    public int ScopeNodeId;
  }

  private struct LabelState {
    public long Position;
    public int AliasTargetLabelId;
  }

  private struct ScopeNode {
    public int ParentNodeId;
    public int ParentContainerNodeId;
    public bool IsContainerScope;
    public string? Name;
    public int FirstChildId;
    public int LastChildId;
    public int NextSiblingId;
    public WriterLabel StartLabel;
    public WriterLabel EndLabel;
    public int AliasedTargetNodeId;
    public int AliasedSharedEntryId;
  }

  private enum FixupKind {
    STREAM_LENGTH,
    LABEL_RELATIVE_TO_BASE,
    LABEL_RELATIVE_TO_MEMBER,
    LABEL_RELATIVE_TO_QUEUE,
    MEMBER_SIZE,
    MEMBER_START_RELATIVE_TO_BASE,
    MEMBER_START_RELATIVE_TO_MEMBER,
    MEMBER_START_RELATIVE_TO_QUEUE,
  }

  private readonly struct Fixup {
    public WriterPatch Patch { get; init; }
    public FixupKind Kind { get; init; }
    public long BasePosition { get; init; }
    public WriterLabel TargetLabel { get; init; }
    public int TargetScopeNodeId { get; init; }
    public string? TargetMemberPath { get; init; }
    public int TargetParentScopeHops { get; init; }
    public int BaseScopeNodeId { get; init; }
    public string? BaseMemberPath { get; init; }
    public int BaseParentScopeHops { get; init; }
    public WriterLabel BaseQueueLabel { get; init; }
  }

  private sealed class SectionScope(WriterLabel startLabel) {
    public WriterLabel StartLabel { get; } = startLabel;
    public List<SectionEntry> Entries { get; } = [];
    public bool IsEmitting { get; set; }
  }

  private sealed class LocalSpaceFrame(long localBase) {
    public long LocalBase { get; } = localBase;

    public Dictionary<string, Stack<SectionScope>> SectionScopes { get; } =
      new(StringComparer.Ordinal);

    public Dictionary<string, List<SectionEntry>> UnemittedSections { get; } =
      new(StringComparer.Ordinal);
  }

  private readonly record struct SectionEntry(
      Action<IBinaryWriter> Write,
      int CapturedContainerNodeId,
      int CapturedMemberNodeId,
      (EndiannessSource Source, Endianness Endianness)? CapturedEndiannessFrame,
      ProvidedNode? CapturedProvidedHead);

  private readonly Stack<LocalSpaceFrame> localSpaceFrames_ = new();
  private readonly HashSet<string> unemittedLocalSpaceSectionNames_ =
      new(StringComparer.Ordinal);
  private readonly Dictionary<object, int> sharedObjectIds_ =
      new(ObjectReferenceEqualityComparer.Instance);
  private readonly List<SharedWriteEntry> sharedEntries_ = [];
  private readonly Stack<int> activeSharedEntryIds_ = new();

  private readonly List<LabelState> labels_ = [];
  private readonly List<ScopeNode> nodes_ = [];
  private readonly Stack<int> containerStack_ = new();
  private readonly List<Fixup> fixups_ = [];
  private int currentNodeId_;

  public ProvidedStack Provided { get; } = new();

  public WriteContext() {
    this.localSpaceFrames_.Push(new LocalSpaceFrame(0L));
    this.nodes_.Add(
        new ScopeNode {
            ParentNodeId = -1,
            ParentContainerNodeId = -1,
            IsContainerScope = true,
            Name = null,
            FirstChildId = -1,
            LastChildId = -1,
            NextSiblingId = -1,
            StartLabel = WriterLabel.Invalid,
            EndLabel = WriterLabel.Invalid,
            AliasedTargetNodeId = -1,
            AliasedSharedEntryId = -1,
        });
    this.containerStack_.Push(0);
    this.currentNodeId_ = 0;
  }

  public long GetLocalPosition(long absolutePosition)
    => absolutePosition - this.localSpaceFrames_.Peek().LocalBase;

  public void PushPositionScope(long absolutePosition)
    => this.localSpaceFrames_.Push(new LocalSpaceFrame(absolutePosition));

  public void PopPositionScope() {
    Asserts.True(this.localSpaceFrames_.Count >= 2);
    var closing = this.localSpaceFrames_.Pop();

    foreach (var pair in closing.UnemittedSections) {
      if (pair.Value.Count > 0) {
        this.unemittedLocalSpaceSectionNames_.Add(pair.Key);
      }
    }

    foreach (var pair in closing.SectionScopes) {
      foreach (var scope in pair.Value) {
        if (!scope.IsEmitting && scope.Entries.Count > 0) {
          this.unemittedLocalSpaceSectionNames_.Add(pair.Key);
        }
      }
    }
  }

  public WriterLabel CreateLabel() {
    var id = this.labels_.Count;
    this.labels_.Add(
        new LabelState {
            Position = -1,
            AliasTargetLabelId = -1,
        });
    return new WriterLabel(id);
  }

  public void MarkLabel(WriterLabel label, long absolutePosition) {
    Asserts.True(label.Id >= 0 && label.Id < this.labels_.Count);
    var state = this.labels_[label.Id];
    state.Position = absolutePosition;
    this.labels_[label.Id] = state;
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
            StartLabel = WriterLabel.Invalid,
            EndLabel = WriterLabel.Invalid,
            AliasedTargetNodeId = -1,
            AliasedSharedEntryId = -1,
        });
    this.containerStack_.Push(nodeId);
    this.currentNodeId_ = nodeId;
  }

  public void PopContainerScope() {
    Asserts.True(this.containerStack_.Count >= 2);
    var poppedContainerId = this.containerStack_.Pop();
    Asserts.Equal(poppedContainerId, this.currentNodeId_);
    this.currentNodeId_ = this.nodes_[poppedContainerId].ParentNodeId;
  }

  public void MarkStartOfMember(string memberName, long absolutePosition) {
    var existingChildId = this.FindDirectNamedChild_(this.currentNodeId_, memberName);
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
              StartLabel = this.CreateLabel(),
              EndLabel = this.CreateLabel(),
              AliasedTargetNodeId = -1,
              AliasedSharedEntryId = -1,
          });
    }

    var childNode = this.nodes_[childId];
    if (!childNode.StartLabel.IsValid) {
      childNode.StartLabel = this.CreateLabel();
      this.nodes_[childId] = childNode;
    }
    if (!childNode.EndLabel.IsValid) {
      childNode.EndLabel = this.CreateLabel();
      this.nodes_[childId] = childNode;
    }

    this.MarkLabel(childNode.StartLabel, absolutePosition);

    if (this.activeSharedEntryIds_.Count > 0) {
      var activeSharedId = this.activeSharedEntryIds_.Peek();
      var entry = this.sharedEntries_[activeSharedId];
      if (entry.ScopeNodeId < 0) {
        entry.ScopeNodeId = childId;
        this.sharedEntries_[activeSharedId] = entry;
      }
    }

    this.currentNodeId_ = childId;
  }

  public void MarkEndOfMember(long absolutePosition) {
    Asserts.True(this.currentNodeId_ > 0);
    var node = this.nodes_[this.currentNodeId_];
    Asserts.False(node.IsContainerScope);
    this.MarkLabel(node.EndLabel, absolutePosition);
    this.currentNodeId_ = node.ParentNodeId;
  }

  public void AddStreamLengthFixup(WriterPatch patch)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.STREAM_LENGTH,
        });

  public void AddLabelPointerFixup(
      WriterPatch patch,
      WriterLabel label)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_BASE,
            TargetLabel = label,
            BasePosition = this.localSpaceFrames_.Peek().LocalBase,
        });

  public void AddLabelPointerRelativeToSelfFixup(
      WriterPatch patch,
      WriterLabel label,
      long pointerAbsolutePosition)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_BASE,
            TargetLabel = label,
            BasePosition = pointerAbsolutePosition,
        });

  public void AddLabelPointerRelativeToMemberFixup(
      WriterPatch patch,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops) {
    var baseScopeNodeId = this.ResolveContainerScope_(baseParentScopeHops);
    this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_MEMBER,
            TargetLabel = label,
            BaseScopeNodeId = baseScopeNodeId,
            BaseMemberPath = baseMemberPath,
            BaseParentScopeHops = baseParentScopeHops,
        });
  }

  public void AddLabelPointerRelativeToQueueFixup(
      WriterPatch patch,
      WriterLabel label,
      string queueName) {
    var queueLabel = this.GetQueueStartLabel_(queueName);
    this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_QUEUE,
            TargetLabel = label,
            BaseQueueLabel = queueLabel,
        });
  }

  public void AddMemberSizeFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops) {
    var targetScopeNodeId = this.ResolveContainerScope_(parentScopeHops);
    this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_SIZE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = memberPath,
            TargetParentScopeHops = parentScopeHops,
        });
  }

  public void AddMemberPointerFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops) {
    var targetScopeNodeId = this.ResolveContainerScope_(parentScopeHops);
    this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_BASE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = memberPath,
            TargetParentScopeHops = parentScopeHops,
            BasePosition = this.localSpaceFrames_.Peek().LocalBase,
        });
  }

  public void AddMemberPointerRelativeToSelfFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      long pointerAbsolutePosition) {
    var targetScopeNodeId = this.ResolveContainerScope_(parentScopeHops);
    this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_BASE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = memberPath,
            TargetParentScopeHops = parentScopeHops,
            BasePosition = pointerAbsolutePosition,
        });
  }

  public void AddMemberPointerRelativeToMemberFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops) {
    var targetScopeNodeId = this.ResolveContainerScope_(targetParentScopeHops);
    var baseScopeNodeId = this.ResolveContainerScope_(baseParentScopeHops);
    this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_MEMBER,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = targetMemberPath,
            TargetParentScopeHops = targetParentScopeHops,
            BaseScopeNodeId = baseScopeNodeId,
            BaseMemberPath = baseMemberPath,
            BaseParentScopeHops = baseParentScopeHops,
        });
  }

  public void AddMemberPointerRelativeToQueueFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName) {
    var targetScopeNodeId = this.ResolveContainerScope_(targetParentScopeHops);
    var queueLabel = this.GetQueueStartLabel_(queueName);
    this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_QUEUE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = targetMemberPath,
            TargetParentScopeHops = targetParentScopeHops,
            BaseQueueLabel = queueLabel,
        });
  }

  public bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle) {
    if (this.sharedObjectIds_.TryGetValue(instance, out var existingId)) {
      handle = new SharedWriteHandle(existingId);
      return false;
    }

    var id = this.sharedEntries_.Count;
    this.sharedEntries_.Add(
        new SharedWriteEntry {
            StartLabel = this.CreateLabel(),
            EndLabel = this.CreateLabel(),
            ScopeNodeId = -1,
        });
    this.sharedObjectIds_[instance] = id;
    handle = new SharedWriteHandle(id);
    return true;
  }

  public void BeginSharedWrite(SharedWriteHandle handle, long absolutePosition) {
    Asserts.True(handle.Id >= 0 && handle.Id < this.sharedEntries_.Count);
    var entry = this.sharedEntries_[handle.Id];
    this.MarkLabel(entry.StartLabel, absolutePosition);
    this.activeSharedEntryIds_.Push(handle.Id);
  }

  public void EndSharedWrite(SharedWriteHandle handle, long absolutePosition) {
    Asserts.True(handle.Id >= 0 && handle.Id < this.sharedEntries_.Count);
    var poppedId = this.activeSharedEntryIds_.Pop();
    Asserts.Equal(handle.Id, poppedId);
    var entry = this.sharedEntries_[handle.Id];
    this.MarkLabel(entry.EndLabel, absolutePosition);
  }

  public void MarkSharedMember(string memberName, SharedWriteHandle handle) {
    Asserts.True(handle.Id >= 0 && handle.Id < this.sharedEntries_.Count);
    var entry = this.sharedEntries_[handle.Id];
    this.AddChild_(
        this.currentNodeId_,
        new ScopeNode {
            ParentContainerNodeId = this.containerStack_.Peek(),
            IsContainerScope = false,
            Name = memberName,
            FirstChildId = -1,
            LastChildId = -1,
            NextSiblingId = -1,
            StartLabel = entry.StartLabel,
            EndLabel = entry.EndLabel,
            AliasedTargetNodeId = entry.ScopeNodeId,
            AliasedSharedEntryId = handle.Id,
        });
  }

  public void AliasLabelToSharedStart(WriterLabel label, SharedWriteHandle handle) {
    Asserts.True(label.Id >= 0 && label.Id < this.labels_.Count);
    Asserts.True(handle.Id >= 0 && handle.Id < this.sharedEntries_.Count);
    var state = this.labels_[label.Id];
    state.AliasTargetLabelId = this.sharedEntries_[handle.Id].StartLabel.Id;
    this.labels_[label.Id] = state;
  }

  public void PushQueueScope(string queueName) {
    var frame = this.localSpaceFrames_.Peek();
    if (!frame.SectionScopes.TryGetValue(queueName, out var stack)) {
      stack = new Stack<SectionScope>();
      frame.SectionScopes[queueName] = stack;
    }

    stack.Push(new SectionScope(this.CreateLabel()));
  }

  public void DeferToQueue(
      string queueName,
      Action<IBinaryWriter> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame) {
    var frame = this.localSpaceFrames_.Peek();
    List<SectionEntry>? targetQueue = null;
    if (frame.SectionScopes.TryGetValue(queueName, out var stack)) {
      foreach (var scope in stack) {
        if (!scope.IsEmitting) {
          targetQueue = scope.Entries;
          break;
        }
      }
    }

    if (targetQueue == null) {
      if (!frame.UnemittedSections.TryGetValue(queueName, out targetQueue!)) {
        targetQueue = [];
        frame.UnemittedSections[queueName] = targetQueue;
      }
    }

    targetQueue.Add(
        new SectionEntry(
            write,
            this.containerStack_.Peek(),
            this.currentNodeId_,
            endiannessFrame,
            this.Provided.Head));
  }

  public void PopAndEmitQueueScope(
      string queueName,
      IBinaryWriter writer,
      long absolutePosition,
      Action<(EndiannessSource Source, Endianness Endianness)?> pushEndiannessFrame,
      Action popEndianness) {
    var frame = this.localSpaceFrames_.Peek();
    Asserts.True(
        frame.SectionScopes.TryGetValue(queueName, out var stack) &&
        stack.Count > 0,
        $"Expected an active queue scope for '{queueName}'.");

    var scope = stack.Peek();
    scope.IsEmitting = true;
    this.MarkLabel(scope.StartLabel, absolutePosition);

    try {
      foreach (var entry in scope.Entries) {
        var prevNodeId = this.currentNodeId_;
        var prevProvided = this.Provided.SwapHead(entry.CapturedProvidedHead);
        this.containerStack_.Push(entry.CapturedContainerNodeId);
        this.currentNodeId_ = entry.CapturedMemberNodeId;
        pushEndiannessFrame(entry.CapturedEndiannessFrame);
        try {
          entry.Write(writer);
        } finally {
          popEndianness();
          this.containerStack_.Pop();
          this.currentNodeId_ = prevNodeId;
          this.Provided.SwapHead(prevProvided);
        }
      }
    } finally {
      stack.Pop();
    }
  }

  public void ResolveAll(IDelayedContentOutputStream outputStream) {
    this.AssertAllSectionsEmitted_();

    var totalLength = outputStream.Position;
    foreach (var fixup in this.fixups_) {
      long resolvedValue;
      switch (fixup.Kind) {
        case FixupKind.STREAM_LENGTH: {
          resolvedValue = totalLength;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_BASE: {
          resolvedValue =
              this.ResolveLabelPosition_(fixup.TargetLabel, "pointer target") -
              fixup.BasePosition;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_MEMBER: {
          var targetPos =
              this.ResolveLabelPosition_(fixup.TargetLabel, "pointer target");
          var baseNode = this.ResolveMemberNode_(
              fixup.BaseScopeNodeId,
              fixup.BaseMemberPath!,
              fixup.BaseParentScopeHops);
          var basePos = this.ResolveLabelPosition_(
              baseNode.StartLabel,
              $"member '{fixup.BaseMemberPath}'");
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_QUEUE: {
          var targetPos =
              this.ResolveLabelPosition_(fixup.TargetLabel, "pointer target");
          var basePos =
              this.ResolveLabelPosition_(fixup.BaseQueueLabel, "queue start");
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.MEMBER_SIZE: {
          var memberNode = this.ResolveMemberNode_(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var startPos = this.ResolveLabelPosition_(
              memberNode.StartLabel,
              $"member '{fixup.TargetMemberPath}' start");
          var endPos = this.ResolveLabelPosition_(
              memberNode.EndLabel,
              $"member '{fixup.TargetMemberPath}' end");
          resolvedValue = endPos - startPos;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_BASE: {
          var memberNode = this.ResolveMemberNode_(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var targetPos = this.ResolveLabelPosition_(
              memberNode.StartLabel,
              $"member '{fixup.TargetMemberPath}'");
          resolvedValue = targetPos - fixup.BasePosition;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_MEMBER: {
          var targetNode = this.ResolveMemberNode_(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var targetPos = this.ResolveLabelPosition_(
              targetNode.StartLabel,
              $"member '{fixup.TargetMemberPath}'");
          var baseNode = this.ResolveMemberNode_(
              fixup.BaseScopeNodeId,
              fixup.BaseMemberPath!,
              fixup.BaseParentScopeHops);
          var basePos = this.ResolveLabelPosition_(
              baseNode.StartLabel,
              $"member '{fixup.BaseMemberPath}'");
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_QUEUE: {
          var targetNode = this.ResolveMemberNode_(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var targetPos = this.ResolveLabelPosition_(
              targetNode.StartLabel,
              $"member '{fixup.TargetMemberPath}'");
          var basePos =
              this.ResolveLabelPosition_(fixup.BaseQueueLabel, "queue start");
          resolvedValue = targetPos - basePos;
          break;
        }
        default:
          throw new ArgumentOutOfRangeException(nameof(fixup.Kind));
      }

      outputStream.PatchIntegerSlot(fixup.Patch, resolvedValue);
    }
  }

  private void AssertAllSectionsEmitted_() {
    var unemitted = new SortedSet<string>(
        this.unemittedLocalSpaceSectionNames_,
        StringComparer.Ordinal);

    foreach (var frame in this.localSpaceFrames_) {
      foreach (var pair in frame.UnemittedSections) {
        if (pair.Value.Count > 0) {
          unemitted.Add(pair.Key);
        }
      }

      foreach (var pair in frame.SectionScopes) {
        foreach (var scope in pair.Value) {
          if (!scope.IsEmitting && scope.Entries.Count > 0) {
            unemitted.Add(pair.Key);
          }
        }
      }
    }

    if (unemitted.Count > 0) {
      var list = string.Join(", ", unemitted.Select(n => $"'{n}'"));
      throw new InvalidOperationException(
          $"Queue(s) {list} had items deferred via WDeferToQueue/DeferToQueue but were never emitted.");
    }
  }

  private WriterLabel GetQueueStartLabel_(string queueName) {
    var frame = this.localSpaceFrames_.Peek();
    if (frame.SectionScopes.TryGetValue(queueName, out var stack) &&
        stack.Count > 0) {
      return stack.Peek().StartLabel;
    }

    throw new InvalidOperationException(
        $"Queue '{queueName}' has no active scope in the current position scope.");
  }

  private int ResolveContainerScope_(int parentScopeHops) {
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
            this.sharedEntries_[currentNode.AliasedSharedEntryId].ScopeNodeId;
        if (targetNodeId >= 0) {
          currentId = targetNodeId;
        }
      }

      var matchedChildId = this.FindNamedDescendantInsideContainers_(currentId, segment);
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
    var childId = this.nodes_[nodeId].FirstChildId;
    while (childId >= 0) {
      var child = this.nodes_[childId];
      if (!child.IsContainerScope &&
          child.Name != null &&
          segment.Equals(child.Name.AsSpan(), StringComparison.Ordinal)) {
        return childId;
      }

      childId = child.NextSiblingId;
    }

    // If the member node wrapped an inner PushContainerScope() container, check inside it.
    if (!this.nodes_[nodeId].IsContainerScope) {
      childId = this.nodes_[nodeId].FirstChildId;
      while (childId >= 0) {
        var child = this.nodes_[childId];
        if (child.IsContainerScope) {
          var inner = this.FindNamedDescendantInsideContainers_(childId, segment);
          if (inner >= 0) {
            return inner;
          }
        }

        childId = child.NextSiblingId;
      }
    }

    return -1;
  }

  private int FindDirectNamedChild_(int nodeId, string memberName) {
    var childId = this.nodes_[nodeId].FirstChildId;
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

    this.nodes_[parentId] = parent;
    return childId;
  }

  private long ResolveLabelPosition_(WriterLabel label, string contextDesc) {
    if (!label.IsValid || label.Id >= this.labels_.Count) {
      throw new InvalidOperationException(
          $"Target position for {contextDesc} was never created.");
    }

    var currentId = label.Id;
    for (var depth = 0; depth < 16; ++depth) {
      var state = this.labels_[currentId];
      if (state.AliasTargetLabelId >= 0) {
        currentId = state.AliasTargetLabelId;
        continue;
      }

      if (state.Position < 0) {
        throw new InvalidOperationException(
            $"Target position for {contextDesc} was never marked.");
      }

      return state.Position;
    }

    throw new InvalidOperationException(
        $"Cyclic alias encountered while resolving {contextDesc}.");
  }
}
