using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfStream(SchemaIntegerType integerType) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddStreamLengthFixup(patch);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfMemberRelativeToScope(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberSizeFixup(patch, memberPath, parentScopeHops);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToScope(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerFixup(patch, memberPath, parentScopeHops);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToSelf(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0) {
    var pointerAbsPos = this.impl_.Position;
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerRelativeToSelfFixup(
        patch,
        memberPath,
        parentScopeHops,
        pointerAbsPos);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToMember(
      SchemaIntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerRelativeToMemberFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        baseMemberPath,
        baseParentScopeHops);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToQueue(
      SchemaIntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddMemberPointerRelativeToQueueFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        queueName);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerScope() => this.context_.PushContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopContainerScope() => this.context_.PopContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfMember(string memberName)
    => this.context_.MarkStartOfMember(memberName, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkEndOfMember()
    => this.context_.MarkEndOfMember(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberScope() => this.context_.PushContainerScope();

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
  public void PushPositionScope()
    => this.context_.PushPositionScope(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopPositionScope() => this.context_.PopPositionScope();
}