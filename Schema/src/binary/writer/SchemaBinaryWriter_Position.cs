using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfStream(
      IntegerType integerType,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddStreamLengthFixup(patch, bytesPerUnit, includedHeaderBytes);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfBasePositionScope(
      IntegerType integerType,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddBasePositionScopeSizeFixup(patch, bytesPerUnit, includedHeaderBytes);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSizeOfMemberRelativeToScope(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddMemberSizeFixup(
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
      long pointerOrigin = 0,
      int targetElementIndex = -1) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddMemberPointerFixup(
        patch,
        memberPath,
        parentScopeHops,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToSelf(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1) {
    var pointerAbsPos = this.impl_.Position;
    var patch = this.ReservePatch(integerType);
    this.Context_.AddMemberPointerRelativeToSelfFixup(
        patch,
        memberPath,
        parentScopeHops,
        pointerAbsPos,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);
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
      long pointerOrigin = 0,
      int targetElementIndex = -1) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddMemberPointerRelativeToMemberFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToDeferred(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string deferredName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.WritePointerToMemberRelativeToDeferred(
        integerType,
        targetMemberPath,
        targetParentScopeHops,
        SchemaKey.From(deferredName),
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToDeferred<TKey>(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      TKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
      where TKey : unmanaged, Enum
    => this.WritePointerToMemberRelativeToDeferred(
        integerType,
        targetMemberPath,
        targetParentScopeHops,
        SchemaKey.From(deferredKey),
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToDeferred(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddMemberPointerRelativeToDeferredFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        deferredKey,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToLabel(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string labelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.WritePointerToMemberRelativeToLabel(
        integerType,
        targetMemberPath,
        targetParentScopeHops,
        SchemaKey.From(labelName),
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToLabel<TKey>(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      TKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
      where TKey : unmanaged, Enum
    => this.WritePointerToMemberRelativeToLabel(
        integerType,
        targetMemberPath,
        targetParentScopeHops,
        SchemaKey.From(labelKey),
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToMemberRelativeToLabel(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      SchemaKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddMemberPointerRelativeToLabelFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        labelKey,
        bytesPerUnit,
        offsetBias,
        pointerOrigin,
        targetElementIndex);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerScope() {
    if (this.context_ == null) {
      this.pendingUntrackedPushDepth_++;
      return;
    }

    this.context_.PushContainerScope();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushTrackedContainerScope(bool cascadeToChildren = false)
    => this.Context_.PushTrackedContainerScope(cascadeToChildren);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopContainerScope() {
    if (this.context_ == null && this.pendingUntrackedPushDepth_ > 0) {
      this.pendingUntrackedPushDepth_--;
      return;
    }

    this.Context_.PopContainerScope();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfMember(string memberName)
    => this.Context_.MarkStartOfMember(memberName, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfTrackedMember(string memberName)
    => this.Context_.MarkStartOfTrackedMember(memberName, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkStartOfElement(int index)
    => this.Context_.MarkStartOfElement(index, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkEndOfMember()
    => this.Context_.MarkEndOfMember(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkEndOfTrackedMember()
    => this.Context_.MarkEndOfTrackedMember(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberScope() => this.Context_.PushTrackedContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopMemberScope() => this.Context_.PopContainerScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle)
    => this.Context_.TryBeginSharedWrite(instance, out handle);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void BeginSharedWrite(SharedWriteHandle handle)
    => this.Context_.BeginSharedWrite(handle, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void EndSharedWrite(SharedWriteHandle handle)
    => this.Context_.EndSharedWrite(handle, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkSharedMember(string memberName, SharedWriteHandle handle)
    => this.Context_.MarkSharedMember(memberName, handle);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AliasLabelToSharedStart(
      WriterLabel label,
      SharedWriteHandle handle)
    => this.Context_.AliasLabelToSharedStart(label, handle);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushBasePositionScope()
    => this.Context_.PushBasePositionScope(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopBasePositionScope()
    => this.Context_.PopBasePositionScope(this.impl_.Position);
}