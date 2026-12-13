using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfStream(
      IntegerType integerType,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddStreamLengthFixup(patch, bytesPerUnit, includedHeaderBytes);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfBasePositionScope(
      IntegerType integerType,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddBasePositionScopeSizeFixup(patch, bytesPerUnit, includedHeaderBytes);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfMemberRelativeToScope(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberSizeFixup(
        patch,
        memberPath,
        parentScopeHops,
        bytesPerUnit,
        includedHeaderBytes);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToScope(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerFixup(
        patch,
        memberPath,
        parentScopeHops,
        bytesPerUnit,
        offsetBias,
        subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToSelf(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var pointerAbsPos = this.impl_.Position;
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerRelativeToSelfFixup(
        patch,
        memberPath,
        parentScopeHops,
        pointerAbsPos,
        bytesPerUnit,
        offsetBias,
        subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToMember(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerRelativeToMemberFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit,
        offsetBias,
        subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToQueue(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerRelativeToQueueFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        queueName,
        bytesPerUnit,
        offsetBias,
        subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerScope() => this.context_.PushContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushTrackedContainerScope(bool cascadeToChildren = false)
    => this.context_.PushTrackedContainerScope(cascadeToChildren);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopContainerScope() => this.context_.PopContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfMember(string memberName)
    => this.context_.MarkStartOfMember(memberName, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfTrackedMember(string memberName)
    => this.context_.MarkStartOfTrackedMember(memberName, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkEndOfMember()
    => this.context_.MarkEndOfMember(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkEndOfTrackedMember()
    => this.context_.MarkEndOfTrackedMember(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberScope() => this.context_.PushTrackedContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopMemberScope() => this.context_.PopContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle)
    => this.context_.TryBeginSharedWrite(instance, out handle);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void BeginSharedWrite(SharedWriteHandle handle)
    => this.context_.BeginSharedWrite(handle, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void EndSharedWrite(SharedWriteHandle handle)
    => this.context_.EndSharedWrite(handle, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkSharedMember(string memberName, SharedWriteHandle handle)
    => this.context_.MarkSharedMember(memberName, handle);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AliasLabelToSharedStart(
      WriterLabel label,
      SharedWriteHandle handle)
    => this.context_.AliasLabelToSharedStart(label, handle);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushBasePositionScope()
    => this.context_.PushBasePositionScope(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopBasePositionScope()
    => this.context_.PopBasePositionScope(this.impl_.Position);
}