using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using schema.binary.io;
using schema.util.asserts;


namespace schema.binary;

internal sealed class WriteContext {
  public WriteContext(ProvidedStack? inheritedProvided = null) {
    this.provided_ = inheritedProvided;
  }

  private WriterLabelTable? labels_;
  private SharedObjectRegistry? sharedObjects_;
  private MemberScopeTree? scopes_;
  private DeferredTracker? deferred_;
  private RelocationFixupTable? fixups_;
  private ProvidedStack? provided_;

  private int containerDepth_;
  private ulong trackedScopeBits_ = 1UL; // bit 0 (root) is always tracked
  private ulong cascadeScopeBits_;
  private Stack<(bool Tracked, bool Cascaded)>? deepScopeTrackStack_;
  private int cascadeTrackDepth_;
  private int memberTrackDepth_;
  private ulong memberTrackStartedBits_;
  private Stack<bool>? deepMemberTrackStack_;
  private List<(int ContainerNodeId, string FullPath, int Offset)>? pendingTrackedPaths_;
  private List<(int MemberNodeId, string FullPath, int Offset)>? pendingMemberContainerPaths_;

  public bool HasProvided => this.provided_ != null;
  internal ProvidedStack? RawProvided => this.provided_;
  internal SharedObjectRegistry? SharedObjects => this.sharedObjects_;
  public ProvidedStack Provided => this.provided_ ??= new();

  public void Reset(ProvidedStack? inheritedProvided = null) {
    this.provided_ = inheritedProvided;
    this.containerDepth_ = 0;
    this.trackedScopeBits_ = 1UL;
    this.cascadeScopeBits_ = 0;
    this.deepScopeTrackStack_?.Clear();
    this.cascadeTrackDepth_ = 0;
    this.memberTrackDepth_ = 0;
    this.memberTrackStartedBits_ = 0;
    this.deepMemberTrackStack_?.Clear();
    this.pendingTrackedPaths_?.Clear();
    this.pendingMemberContainerPaths_?.Clear();
    this.labels_?.Reset();
    this.sharedObjects_?.Reset();
    this.scopes_?.Reset();
    this.deferred_?.Reset();
    this.fixups_?.Reset();
  }

  private WriterLabelTable GetOrCreateLabels_() => this.labels_ ??= new();

  private SharedObjectRegistry GetOrCreateSharedObjects_()
    => this.sharedObjects_ ??= new(this.GetOrCreateLabels_());

  private MemberScopeTree GetOrCreateScopes_()
    => this.scopes_ ??= new(this.GetOrCreateLabels_(), this);

  private DeferredTracker GetOrCreateDeferred_()
    => this.deferred_ ??= new(this.GetOrCreateLabels_());

  private RelocationFixupTable GetOrCreateFixups_()
    => this.fixups_ ??= new();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetLocalPosition(long absolutePosition)
    => this.deferred_ != null
        ? this.deferred_.GetLocalPosition(absolutePosition)
        : absolutePosition;

  public void PushBasePositionScope(long absolutePosition)
    => this.GetOrCreateDeferred_().PushBasePositionScope(absolutePosition);

  public void PopBasePositionScope(long absolutePosition)
    => this.GetOrCreateDeferred_().PopBasePositionScope(absolutePosition);

  public WriterLabel CreateLabel() => this.GetOrCreateLabels_().Create();

  public void MarkLabel(WriterLabel label, long absolutePosition)
    => this.GetOrCreateLabels_().Mark(label, absolutePosition);

  public void MarkNamedLabel(SchemaKey labelKey, long absolutePosition)
    => this.GetOrCreateDeferred_().MarkNamedLabel(labelKey, absolutePosition);

  public WriterLabel GetOrCreateNamedLabel(SchemaKey labelKey)
    => this.GetOrCreateDeferred_().GetOrCreateNamedLabel(labelKey);

  public WriterLabel GetDeferredStartLabel(SchemaKey deferredKey)
    => this.GetOrCreateDeferred_().GetDeferredStartLabel(deferredKey);

  public bool IsCurrentScopeTracked {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get {
      if (this.containerDepth_ < 64) {
        return (this.trackedScopeBits_ & (1UL << this.containerDepth_)) != 0;
      }

      return this.deepScopeTrackStack_!.Peek().Tracked;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerScope() {
    var parentNodeId = this.pendingMemberContainerPaths_ is { Count: > 0 } ||
                       this.pendingTrackedPaths_ is { Count: > 0 }
        ? this.scopes_?.CurrentNodeId ?? -1
        : -1;
    var hasPendingTarget =
        parentNodeId >= 0 && this.HasPendingPathForParent_(parentNodeId);
    var tracked = this.cascadeTrackDepth_ > 0 || hasPendingTarget;
    this.PushScopeTrackingState_(tracked, cascaded: false);
    if (tracked) {
      var scopes = this.GetOrCreateScopes_();
      scopes.PushContainerScope();
      if (hasPendingTarget) {
        this.PromotePendingPathsToContainer_(
            parentNodeId,
            scopes.CurrentContainerNodeId);
      }
    }
  }

  public void PushTrackedContainerScope(bool cascadeToChildren = false) {
    var parentNodeId = this.pendingMemberContainerPaths_ is { Count: > 0 } ||
                       this.pendingTrackedPaths_ is { Count: > 0 }
        ? this.scopes_?.CurrentNodeId ?? -1
        : -1;
    this.PushScopeTrackingState_(tracked: true, cascaded: cascadeToChildren);
    if (cascadeToChildren) {
      this.cascadeTrackDepth_++;
    }
    var scopes = this.GetOrCreateScopes_();
    scopes.PushContainerScope();
    if (parentNodeId >= 0) {
      this.PromotePendingPathsToContainer_(
          parentNodeId,
          scopes.CurrentContainerNodeId);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopContainerScope() {
    var (tracked, cascaded) = this.PopScopeTrackingState_();
    if (cascaded) {
      this.cascadeTrackDepth_--;
    }
    if (tracked) {
      var poppedContainerId = this.scopes_!.PopContainerScope();
      if (this.pendingTrackedPaths_ is { Count: > 0 } paths) {
        for (var i = paths.Count - 1; i >= 0; --i) {
          if (paths[i].ContainerNodeId == poppedContainerId) {
            paths.RemoveAt(i);
          }
        }
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfMember(string memberName, long absolutePosition) {
    if (!this.IsCurrentScopeTracked) {
      return;
    }

    this.MarkStartOfTrackedPathMember_(memberName, absolutePosition);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkEndOfMember(long absolutePosition) {
    if (!this.IsCurrentScopeTracked) {
      return;
    }

    this.MarkEndOfTrackedPathMember_(absolutePosition);
  }

  public void MarkStartOfElement(int index, long absolutePosition) {
    if (!this.IsCurrentScopeTracked) {
      return;
    }

    this.scopes_!.MarkStartOfElement(index, absolutePosition);
  }

  public void MarkStartOfTrackedMember(string memberName, long absolutePosition) {
    this.cascadeTrackDepth_++;
    var started = this.IsCurrentScopeTracked;
    if (this.memberTrackDepth_ < 64) {
      var bit = 1UL << this.memberTrackDepth_;
      this.memberTrackStartedBits_ = started
          ? this.memberTrackStartedBits_ | bit
          : this.memberTrackStartedBits_ & ~bit;
    } else {
      (this.deepMemberTrackStack_ ??= new()).Push(started);
    }
    this.memberTrackDepth_++;
    if (started) {
      this.MarkStartOfTrackedPathMember_(memberName, absolutePosition);
    }
  }

  public void MarkEndOfTrackedMember(long absolutePosition) {
    Asserts.True(this.memberTrackDepth_ > 0);
    this.cascadeTrackDepth_--;
    var depth = --this.memberTrackDepth_;
    var started = depth < 64
        ? (this.memberTrackStartedBits_ & (1UL << depth)) != 0
        : this.deepMemberTrackStack_!.Pop();
    if (started) {
      this.MarkEndOfTrackedPathMember_(absolutePosition);
    }
  }

  private void MarkStartOfTrackedPathMember_(
      string memberName,
      long absolutePosition) {
    var scopes = this.GetOrCreateScopes_();
    var containerIdBefore = scopes.CurrentContainerNodeId;
    scopes.MarkStartOfMember(memberName, absolutePosition);
    if (this.pendingTrackedPaths_ is not { Count: > 0 } paths) {
      return;
    }

    var memberNodeId = scopes.CurrentNodeId;
    for (var i = 0; i < paths.Count; ++i) {
      var (containerNodeId, fullPath, offset) = paths[i];
      if (containerNodeId == containerIdBefore &&
          TryConsumePathSegment_(fullPath, offset, memberName, out var nextOffset) &&
          nextOffset < fullPath.Length) {
        var memberPaths = this.pendingMemberContainerPaths_ ??= new();
        var entry = (memberNodeId, fullPath, nextOffset);
        if (!memberPaths.Contains(entry)) {
          memberPaths.Add(entry);
        }
      }
    }
  }

  private void MarkEndOfTrackedPathMember_(long absolutePosition) {
    var scopes = this.scopes_!;
    if (this.pendingMemberContainerPaths_ is { Count: > 0 } memberPaths) {
      var endingMemberId = scopes.CurrentNodeId;
      for (var i = memberPaths.Count - 1; i >= 0; --i) {
        if (memberPaths[i].MemberNodeId == endingMemberId) {
          memberPaths.RemoveAt(i);
        }
      }
    }

    scopes.MarkEndOfMember(absolutePosition);
  }

  private int ResolveAndTrackMemberScope_(
      int parentScopeHops,
      string memberPath) {
    var targetContainerId =
        this.GetOrCreateScopes_().ResolveContainerScope(parentScopeHops);
    if (memberPath.IndexOf('.') >= 0) {
      var paths = this.pendingTrackedPaths_ ??= new();
      var entry = (targetContainerId, memberPath, 0);
      if (!paths.Contains(entry)) {
        paths.Add(entry);
      }
    }
    return targetContainerId;
  }

  private bool HasPendingPathForParent_(int parentNodeId) {
    if (this.pendingMemberContainerPaths_ is { Count: > 0 } memberPaths) {
      for (var i = 0; i < memberPaths.Count; ++i) {
        if (memberPaths[i].MemberNodeId == parentNodeId) {
          return true;
        }
      }
    }

    if (this.pendingTrackedPaths_ is { Count: > 0 } trackedPaths) {
      for (var i = 0; i < trackedPaths.Count; ++i) {
        if (trackedPaths[i].ContainerNodeId == parentNodeId) {
          return true;
        }
      }
    }

    return false;
  }

  private void PromotePendingPathsToContainer_(
      int parentNodeId,
      int newContainerId) {
    if (this.pendingMemberContainerPaths_ is { Count: > 0 } memberPaths) {
      for (var i = 0; i < memberPaths.Count; ++i) {
        var (memberNodeId, fullPath, offset) = memberPaths[i];
        if (memberNodeId == parentNodeId) {
          var paths = this.pendingTrackedPaths_ ??= new();
          var entry = (newContainerId, fullPath, offset);
          if (!paths.Contains(entry)) {
            paths.Add(entry);
          }
        }
      }
    }

    if (this.pendingTrackedPaths_ is { Count: > 0 } trackedPaths) {
      var count = trackedPaths.Count;
      for (var i = 0; i < count; ++i) {
        var (containerNodeId, fullPath, offset) = trackedPaths[i];
        if (containerNodeId == parentNodeId) {
          var entry = (newContainerId, fullPath, offset);
          if (!trackedPaths.Contains(entry)) {
            trackedPaths.Add(entry);
          }
        }
      }
    }
  }

  private static bool TryConsumePathSegment_(
      string fullPath,
      int offset,
      string segment,
      out int nextOffset) {
    var dotIndex = fullPath.IndexOf('.', offset);
    if (dotIndex < 0) {
      nextOffset = fullPath.Length;
      return false;
    }
    if (!fullPath.AsSpan(offset, dotIndex - offset)
                 .Equals(segment.AsSpan(), StringComparison.Ordinal)) {
      nextOffset = fullPath.Length;
      return false;
    }

    nextOffset = dotIndex + 1;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void PushScopeTrackingState_(bool tracked, bool cascaded) {
    var depth = ++this.containerDepth_;
    if (depth < 64) {
      var bit = 1UL << depth;
      this.trackedScopeBits_ = tracked
          ? this.trackedScopeBits_ | bit
          : this.trackedScopeBits_ & ~bit;
      this.cascadeScopeBits_ = cascaded
          ? this.cascadeScopeBits_ | bit
          : this.cascadeScopeBits_ & ~bit;
    } else {
      (this.deepScopeTrackStack_ ??= new()).Push((tracked, cascaded));
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private (bool Tracked, bool Cascaded) PopScopeTrackingState_() {
    var depth = this.containerDepth_;
    Asserts.True(depth >= 1);
    bool tracked;
    bool cascaded;
    if (depth < 64) {
      var bit = 1UL << depth;
      tracked = (this.trackedScopeBits_ & bit) != 0;
      cascaded = (this.cascadeScopeBits_ & bit) != 0;
    } else {
      (tracked, cascaded) = this.deepScopeTrackStack_!.Pop();
    }

    this.containerDepth_ = depth - 1;
    return (tracked, cascaded);
  }

  internal bool SwapCurrentScopeTracked(bool tracked) {
    if (this.containerDepth_ < 64) {
      var bit = 1UL << this.containerDepth_;
      var prev = (this.trackedScopeBits_ & bit) != 0;
      this.trackedScopeBits_ = tracked
          ? this.trackedScopeBits_ | bit
          : this.trackedScopeBits_ & ~bit;
      return prev;
    }

    var top = this.deepScopeTrackStack_!.Pop();
    this.deepScopeTrackStack_.Push((tracked, top.Cascaded));
    return top.Tracked;
  }

  public void AddStreamLengthFixup(
      WriterPatch patch,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0)
    => this.GetOrCreateFixups_().AddStreamLength(patch, bytesPerUnit, includedHeaderBytes);

  public void AddBasePositionScopeSizeFixup(
      WriterPatch patch,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0) {
    var (localBase, endLabel) =
        this.GetOrCreateDeferred_().GetCurrentPositionScopeBounds();
    this.GetOrCreateFixups_().AddBasePositionScopeSize(
        patch,
        localBase,
        endLabel,
        bytesPerUnit,
        includedHeaderBytes);
  }

  public void AddLabelPointerFixup(
      WriterPatch patch,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      bool hasNullValue = false,
      long nullValue = 0,
      bool nullWhenEmpty = false)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToBase(
        patch,
        label,
        this.deferred_ != null ? this.deferred_.CurrentLocalBase : 0L,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        hasNullValue,
        nullValue,
        nullWhenEmpty);

  public void AddLabelPointerRelativeToSelfFixup(
      WriterPatch patch,
      WriterLabel label,
      long pointerAbsolutePosition,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      bool hasNullValue = false,
      long nullValue = 0,
      bool nullWhenEmpty = false)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToBase(
        patch,
        label,
        pointerAbsolutePosition,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        hasNullValue,
        nullValue,
        nullWhenEmpty);

  public void AddLabelPointerRelativeToMemberFixup(
      WriterPatch patch,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      bool hasNullValue = false,
      long nullValue = 0,
      bool nullWhenEmpty = false)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToMember(
        patch,
        label,
        this.ResolveAndTrackMemberScope_(baseParentScopeHops, baseMemberPath),
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        hasNullValue,
        nullValue,
        nullWhenEmpty);

  public void AddLabelPointerRelativeToLabelFixup(
      WriterPatch patch,
      WriterLabel label,
      WriterLabel baseAnchorLabel,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      bool hasNullValue = false,
      long nullValue = 0,
      bool nullWhenEmpty = false)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToLabel(
        patch,
        label,
        baseAnchorLabel,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        hasNullValue,
        nullValue,
        nullWhenEmpty);

  public void AddComputedFixup(
      WriterPatch patch,
      WriterLabel startLabel,
      WriterLabel endLabel,
      ComputedFixupHandler computeValue)
    => this.GetOrCreateFixups_().AddComputed(patch, startLabel, endLabel, computeValue);

  public void AddMemberComputedFixup(
      WriterPatch patch,
      string startMemberPath,
      int startParentScopeHops,
      ComputedFixupHandler computeValue,
      string? endMemberPath = null,
      int endParentScopeHops = 0) {
    var startScopeNodeId =
        this.ResolveAndTrackMemberScope_(startParentScopeHops, startMemberPath);
    var endScopeNodeId = endMemberPath != null
        ? this.ResolveAndTrackMemberScope_(endParentScopeHops, endMemberPath)
        : 0;
    this.GetOrCreateFixups_().AddMemberComputed(
        patch,
        startScopeNodeId,
        startMemberPath,
        startParentScopeHops,
        computeValue,
        endScopeNodeId,
        endMemberPath,
        endParentScopeHops);
  }

  public void AddMemberSizeFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0)
    => this.GetOrCreateFixups_().AddMemberSize(
        patch,
        this.ResolveAndTrackMemberScope_(parentScopeHops, memberPath),
        memberPath,
        parentScopeHops,
        bytesPerUnit,
        includedHeaderBytes);

  public void AddMemberPointerFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToBase(
        patch,
        this.ResolveAndTrackMemberScope_(parentScopeHops, memberPath),
        memberPath,
        parentScopeHops,
        this.deferred_ != null ? this.deferred_.CurrentLocalBase : 0L,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  public void AddMemberPointerRelativeToSelfFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      long pointerAbsolutePosition,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToBase(
        patch,
        this.ResolveAndTrackMemberScope_(parentScopeHops, memberPath),
        memberPath,
        parentScopeHops,
        pointerAbsolutePosition,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  public void AddMemberPointerRelativeToMemberFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToMember(
        patch,
        this.ResolveAndTrackMemberScope_(targetParentScopeHops, targetMemberPath),
        targetMemberPath,
        targetParentScopeHops,
        this.ResolveAndTrackMemberScope_(baseParentScopeHops, baseMemberPath),
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  public void AddMemberPointerRelativeToDeferredFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToLabel(
        patch,
        this.ResolveAndTrackMemberScope_(targetParentScopeHops, targetMemberPath),
        targetMemberPath,
        targetParentScopeHops,
        this.GetOrCreateDeferred_().GetDeferredStartLabel(deferredKey),
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  public void AddMemberPointerRelativeToLabelFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      SchemaKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToLabel(
        patch,
        this.ResolveAndTrackMemberScope_(targetParentScopeHops, targetMemberPath),
        targetMemberPath,
        targetParentScopeHops,
        this.GetOrCreateDeferred_().GetOrCreateNamedLabel(labelKey),
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  public bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle)
    => this.GetOrCreateSharedObjects_().TryBeginWrite(instance, out handle);

  public void BeginSharedWrite(SharedWriteHandle handle, long absolutePosition)
    => this.GetOrCreateSharedObjects_().BeginWrite(handle, absolutePosition);

  public void EndSharedWrite(SharedWriteHandle handle, long absolutePosition)
    => this.GetOrCreateSharedObjects_().EndWrite(handle, absolutePosition);

  public void MarkSharedMember(string memberName, SharedWriteHandle handle)
    => this.GetOrCreateScopes_().MarkSharedMember(memberName, handle);

  public void AliasLabelToSharedStart(WriterLabel label, SharedWriteHandle handle)
    => this.GetOrCreateLabels_().Alias(
        label,
        this.GetOrCreateSharedObjects_().GetEntry(handle).StartLabel);

  public void PushDeferredScope(SchemaKey deferredKey)
    => this.GetOrCreateDeferred_().PushDeferredScope(deferredKey);

  public void DeferTo(
      SchemaKey deferredKey,
      Action<IBinaryWriter> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame)
    => this.GetOrCreateDeferred_().DeferTo(
        deferredKey,
        write,
        this.IsCurrentScopeTracked ? (this.scopes_?.CurrentContainerNodeId ?? 0) : 0,
        this.IsCurrentScopeTracked ? (this.scopes_?.CurrentNodeId ?? 0) : 0,
        this.IsCurrentScopeTracked,
        endiannessFrame,
        this.provided_?.Head);

  public void DeferTo<TState>(
      SchemaKey deferredKey,
      TState state,
      Action<IBinaryWriter, TState> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame)
    => this.GetOrCreateDeferred_().DeferTo(
        deferredKey,
        state,
        write,
        this.IsCurrentScopeTracked ? (this.scopes_?.CurrentContainerNodeId ?? 0) : 0,
        this.IsCurrentScopeTracked ? (this.scopes_?.CurrentNodeId ?? 0) : 0,
        this.IsCurrentScopeTracked,
        endiannessFrame,
        this.provided_?.Head);

  public void PopAndEmitDeferredScope(
      SchemaKey deferredKey,
      IBinaryWriter writer,
      DelayedContentOutputStream outputStream,
      uint align = 0)
    => this.GetOrCreateDeferred_().PopAndEmitDeferredScope(
        deferredKey,
        writer,
        this.scopes_,
        this.provided_,
        outputStream,
        this,
        align);

  public void ResolveAll(IDelayedContentOutputStream outputStream) {
    this.deferred_?.AssertAllDeferredEmitted();
    if (this.fixups_ != null) {
      this.fixups_.ResolveAll(
          outputStream,
          this.GetOrCreateLabels_(),
          this.GetOrCreateScopes_());
    }
  }
}
