using System;

using schema.binary.io;


namespace schema.binary;

internal sealed class WriteContext {
  private WriterLabelTable? labels_;
  private SharedObjectRegistry? sharedObjects_;
  private MemberScopeTree? scopes_;
  private DeferredQueueTracker? queues_;
  private RelocationFixupTable? fixups_;
  private ProvidedStack? provided_;

  public ProvidedStack Provided => this.provided_ ??= new();

  private WriterLabelTable GetOrCreateLabels_() => this.labels_ ??= new();

  private SharedObjectRegistry GetOrCreateSharedObjects_()
    => this.sharedObjects_ ??= new(this.GetOrCreateLabels_());

  private MemberScopeTree GetOrCreateScopes_()
    => this.scopes_ ??= new(this.GetOrCreateLabels_(), () => this.sharedObjects_);

  private DeferredQueueTracker GetOrCreateQueues_()
    => this.queues_ ??= new(this.GetOrCreateLabels_());

  private RelocationFixupTable GetOrCreateFixups_()
    => this.fixups_ ??= new();

  public long GetLocalPosition(long absolutePosition)
    => this.queues_ != null
        ? this.queues_.GetLocalPosition(absolutePosition)
        : absolutePosition;

  public void PushPositionScope(long absolutePosition)
    => this.GetOrCreateQueues_().PushPositionScope(absolutePosition);

  public void PopPositionScope() => this.GetOrCreateQueues_().PopPositionScope();

  public WriterLabel CreateLabel() => this.GetOrCreateLabels_().Create();

  public void MarkLabel(WriterLabel label, long absolutePosition)
    => this.GetOrCreateLabels_().Mark(label, absolutePosition);

  public void PushContainerScope() => this.GetOrCreateScopes_().PushContainerScope();

  public void PopContainerScope() => this.GetOrCreateScopes_().PopContainerScope();

  public void MarkStartOfMember(string memberName, long absolutePosition)
    => this.GetOrCreateScopes_().MarkStartOfMember(memberName, absolutePosition);

  public void MarkEndOfMember(long absolutePosition)
    => this.GetOrCreateScopes_().MarkEndOfMember(absolutePosition);

  public void AddStreamLengthFixup(
      WriterPatch patch,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0)
    => this.GetOrCreateFixups_().AddStreamLength(patch, bytesPerUnit, includedHeaderBytes);

  public void AddLabelPointerFixup(
      WriterPatch patch,
      WriterLabel label,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToBase(
        patch,
        label,
        this.queues_ != null ? this.queues_.CurrentLocalBase : 0L,
        bytesPerUnit);

  public void AddLabelPointerRelativeToSelfFixup(
      WriterPatch patch,
      WriterLabel label,
      long pointerAbsolutePosition,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToBase(
        patch,
        label,
        pointerAbsolutePosition,
        bytesPerUnit);

  public void AddLabelPointerRelativeToMemberFixup(
      WriterPatch patch,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToMember(
        patch,
        label,
        this.GetOrCreateScopes_().ResolveContainerScope(baseParentScopeHops),
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit);

  public void AddLabelPointerRelativeToQueueFixup(
      WriterPatch patch,
      WriterLabel label,
      string queueName,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddLabelPointerRelativeToQueue(
        patch,
        label,
        this.GetOrCreateQueues_().GetQueueStartLabel(queueName),
        bytesPerUnit);

  public void AddComputedFixup(
      WriterPatch patch,
      WriterLabel startLabel,
      WriterLabel endLabel,
      ComputedFixupHandler computeValue)
    => this.GetOrCreateFixups_().AddComputed(patch, startLabel, endLabel, computeValue);

  public void AddMemberSizeFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0)
    => this.GetOrCreateFixups_().AddMemberSize(
        patch,
        this.GetOrCreateScopes_().ResolveContainerScope(parentScopeHops),
        memberPath,
        parentScopeHops,
        bytesPerUnit,
        includedHeaderBytes);

  public void AddMemberPointerFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToBase(
        patch,
        this.GetOrCreateScopes_().ResolveContainerScope(parentScopeHops),
        memberPath,
        parentScopeHops,
        this.queues_ != null ? this.queues_.CurrentLocalBase : 0L,
        bytesPerUnit);

  public void AddMemberPointerRelativeToSelfFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      long pointerAbsolutePosition,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToBase(
        patch,
        this.GetOrCreateScopes_().ResolveContainerScope(parentScopeHops),
        memberPath,
        parentScopeHops,
        pointerAbsolutePosition,
        bytesPerUnit);

  public void AddMemberPointerRelativeToMemberFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToMember(
        patch,
        this.GetOrCreateScopes_().ResolveContainerScope(targetParentScopeHops),
        targetMemberPath,
        targetParentScopeHops,
        this.GetOrCreateScopes_().ResolveContainerScope(baseParentScopeHops),
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit);

  public void AddMemberPointerRelativeToQueueFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName,
      uint bytesPerUnit = 1)
    => this.GetOrCreateFixups_().AddMemberPointerRelativeToQueue(
        patch,
        this.GetOrCreateScopes_().ResolveContainerScope(targetParentScopeHops),
        targetMemberPath,
        targetParentScopeHops,
        this.GetOrCreateQueues_().GetQueueStartLabel(queueName),
        bytesPerUnit);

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

  public void PushQueueScope(string queueName)
    => this.GetOrCreateQueues_().PushQueueScope(queueName);

  public void DeferToQueue(
      string queueName,
      Action<IBinaryWriter> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame)
    => this.GetOrCreateQueues_().DeferToQueue(
        queueName,
        write,
        this.scopes_?.CurrentContainerNodeId ?? 0,
        this.scopes_?.CurrentNodeId ?? 0,
        endiannessFrame,
        this.provided_?.Head);

  public void DeferToQueue<TState>(
      string queueName,
      TState state,
      Action<IBinaryWriter, TState> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame)
    => this.GetOrCreateQueues_().DeferToQueue(
        queueName,
        state,
        write,
        this.scopes_?.CurrentContainerNodeId ?? 0,
        this.scopes_?.CurrentNodeId ?? 0,
        endiannessFrame,
        this.provided_?.Head);

  public void PopAndEmitQueueScope(
      string queueName,
      IBinaryWriter writer,
      long absolutePosition,
      DelayedContentOutputStream outputStream)
    => this.GetOrCreateQueues_().PopAndEmitQueueScope(
        queueName,
        writer,
        absolutePosition,
        this.GetOrCreateScopes_(),
        this.Provided,
        outputStream);

  public void ResolveAll(IDelayedContentOutputStream outputStream) {
    this.queues_?.AssertAllQueuesEmitted();
    if (this.fixups_ != null) {
      this.fixups_.ResolveAll(
          outputStream,
          this.GetOrCreateLabels_(),
          this.GetOrCreateScopes_());
    }
  }
}
