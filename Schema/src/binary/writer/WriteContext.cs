using System;

using schema.binary.io;


namespace schema.binary;

internal sealed class WriteContext {
  private readonly WriterLabelTable labels_;
  private readonly SharedObjectRegistry sharedObjects_;
  private readonly MemberScopeTree scopes_;
  private readonly DeferredQueueTracker queues_;
  private readonly RelocationFixupTable fixups_;

  public ProvidedStack Provided { get; } = new();

  public WriteContext() {
    this.labels_ = new WriterLabelTable();
    this.sharedObjects_ = new SharedObjectRegistry(this.labels_);
    this.scopes_ = new MemberScopeTree(this.labels_, this.sharedObjects_);
    this.queues_ = new DeferredQueueTracker(this.labels_);
    this.fixups_ = new RelocationFixupTable();
  }

  public long GetLocalPosition(long absolutePosition)
    => this.queues_.GetLocalPosition(absolutePosition);

  public void PushPositionScope(long absolutePosition)
    => this.queues_.PushPositionScope(absolutePosition);

  public void PopPositionScope() => this.queues_.PopPositionScope();

  public WriterLabel CreateLabel() => this.labels_.Create();

  public void MarkLabel(WriterLabel label, long absolutePosition)
    => this.labels_.Mark(label, absolutePosition);

  public void PushContainerScope() => this.scopes_.PushContainerScope();

  public void PopContainerScope() => this.scopes_.PopContainerScope();

  public void MarkStartOfMember(string memberName, long absolutePosition)
    => this.scopes_.MarkStartOfMember(memberName, absolutePosition);

  public void MarkEndOfMember(long absolutePosition)
    => this.scopes_.MarkEndOfMember(absolutePosition);

  public void AddStreamLengthFixup(WriterPatch patch)
    => this.fixups_.AddStreamLength(patch);

  public void AddLabelPointerFixup(
      WriterPatch patch,
      WriterLabel label)
    => this.fixups_.AddLabelPointerRelativeToBase(
        patch,
        label,
        this.queues_.CurrentLocalBase);

  public void AddLabelPointerRelativeToSelfFixup(
      WriterPatch patch,
      WriterLabel label,
      long pointerAbsolutePosition)
    => this.fixups_.AddLabelPointerRelativeToBase(
        patch,
        label,
        pointerAbsolutePosition);

  public void AddLabelPointerRelativeToMemberFixup(
      WriterPatch patch,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops)
    => this.fixups_.AddLabelPointerRelativeToMember(
        patch,
        label,
        this.scopes_.ResolveContainerScope(baseParentScopeHops),
        baseMemberPath,
        baseParentScopeHops);

  public void AddLabelPointerRelativeToQueueFixup(
      WriterPatch patch,
      WriterLabel label,
      string queueName)
    => this.fixups_.AddLabelPointerRelativeToQueue(
        patch,
        label,
        this.queues_.GetQueueStartLabel(queueName));

  public void AddMemberSizeFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops)
    => this.fixups_.AddMemberSize(
        patch,
        this.scopes_.ResolveContainerScope(parentScopeHops),
        memberPath,
        parentScopeHops);

  public void AddMemberPointerFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops)
    => this.fixups_.AddMemberPointerRelativeToBase(
        patch,
        this.scopes_.ResolveContainerScope(parentScopeHops),
        memberPath,
        parentScopeHops,
        this.queues_.CurrentLocalBase);

  public void AddMemberPointerRelativeToSelfFixup(
      WriterPatch patch,
      string memberPath,
      int parentScopeHops,
      long pointerAbsolutePosition)
    => this.fixups_.AddMemberPointerRelativeToBase(
        patch,
        this.scopes_.ResolveContainerScope(parentScopeHops),
        memberPath,
        parentScopeHops,
        pointerAbsolutePosition);

  public void AddMemberPointerRelativeToMemberFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops)
    => this.fixups_.AddMemberPointerRelativeToMember(
        patch,
        this.scopes_.ResolveContainerScope(targetParentScopeHops),
        targetMemberPath,
        targetParentScopeHops,
        this.scopes_.ResolveContainerScope(baseParentScopeHops),
        baseMemberPath,
        baseParentScopeHops);

  public void AddMemberPointerRelativeToQueueFixup(
      WriterPatch patch,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName)
    => this.fixups_.AddMemberPointerRelativeToQueue(
        patch,
        this.scopes_.ResolveContainerScope(targetParentScopeHops),
        targetMemberPath,
        targetParentScopeHops,
        this.queues_.GetQueueStartLabel(queueName));

  public bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle)
    => this.sharedObjects_.TryBeginWrite(instance, out handle);

  public void BeginSharedWrite(SharedWriteHandle handle, long absolutePosition)
    => this.sharedObjects_.BeginWrite(handle, absolutePosition);

  public void EndSharedWrite(SharedWriteHandle handle, long absolutePosition)
    => this.sharedObjects_.EndWrite(handle, absolutePosition);

  public void MarkSharedMember(string memberName, SharedWriteHandle handle)
    => this.scopes_.MarkSharedMember(memberName, handle);

  public void AliasLabelToSharedStart(WriterLabel label, SharedWriteHandle handle)
    => this.labels_.Alias(label, this.sharedObjects_.GetEntry(handle).StartLabel);

  public void PushQueueScope(string queueName)
    => this.queues_.PushQueueScope(queueName);

  public void DeferToQueue(
      string queueName,
      Action<IBinaryWriter> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame)
    => this.queues_.DeferToQueue(
        queueName,
        write,
        this.scopes_.CurrentContainerNodeId,
        this.scopes_.CurrentNodeId,
        endiannessFrame,
        this.Provided.Head);

  public void PopAndEmitQueueScope(
      string queueName,
      IBinaryWriter writer,
      long absolutePosition,
      Action<(EndiannessSource Source, Endianness Endianness)?> pushEndiannessFrame,
      Action popEndianness)
    => this.queues_.PopAndEmitQueueScope(
        queueName,
        writer,
        absolutePosition,
        this.scopes_,
        this.Provided,
        pushEndiannessFrame,
        popEndianness);

  public void ResolveAll(IDelayedContentOutputStream outputStream) {
    this.queues_.AssertAllQueuesEmitted();
    this.fixups_.ResolveAll(outputStream, this.labels_, this.scopes_);
  }
}
