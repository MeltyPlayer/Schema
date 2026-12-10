using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using schema.util.streams;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long ScopedWrite(Action scopedWrite)
    => this.impl_.ScopedWrite(scopedWrite);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetLocalPosition()
    => this.context_.GetLocalPosition(this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetLocalPosition(long absolutePosition)
    => this.context_.GetLocalPosition(absolutePosition);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetAbsolutePosition() => this.impl_.Position;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public WriterPatch ReservePatch(SchemaIntegerType integerType)
    => this.impl_.ReserveIntegerSlot(
        integerType,
        this.IsOppositeEndiannessOfSystem);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ResolvePatch(WriterPatch patch, long value)
    => this.impl_.PatchIntegerSlot(patch, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public WriterLabel CreateLabel() => this.context_.CreateLabel();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkLabel(WriterLabel label)
    => this.context_.MarkLabel(label, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabel(
      SchemaIntegerType integerType,
      WriterLabel label) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerFixup(patch, label);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToSelf(
      SchemaIntegerType integerType,
      WriterLabel label) {
    var pointerAbsPos = this.impl_.Position;
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerRelativeToSelfFixup(
        patch,
        label,
        pointerAbsPos);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToMember(
      SchemaIntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerRelativeToMemberFixup(
        patch,
        label,
        baseMemberPath,
        baseParentScopeHops);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToQueue(
      SchemaIntegerType integerType,
      WriterLabel label,
      string queueName) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerRelativeToQueueFixup(
        patch,
        label,
        queueName);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteAndCopyTo(Stream stream)
    => this.CompleteAndCopyTo(new WritableStream(stream));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteAndCopyTo(ISizedWritableStream stream) {
    this.context_.ResolveAll(this.impl_);
    this.impl_.CompleteAndCopyTo(stream);
  }

  public Task CompleteAndCopyToAsync(Stream stream) {
    this.context_.ResolveAll(this.impl_);
    return this.impl_.CompleteAndCopyToAsync(stream);
  }

  public Task CompleteAndCopyToAsync(ISizedWritableStream stream) {
    this.CompleteAndCopyTo(stream);
    return Task.CompletedTask;
  }
}