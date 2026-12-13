using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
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
  public WriterPatch ReservePatch(IntegerType integerType)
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
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerFixup(patch, label, bytesPerUnit, offsetBias, subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var pointerAbsPos = this.impl_.Position;
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerRelativeToSelfFixup(
        patch,
        label,
        pointerAbsPos,
        bytesPerUnit,
        offsetBias,
        subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerRelativeToMemberFixup(
        patch,
        label,
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit,
        offsetBias,
        subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToQueue(
      IntegerType integerType,
      WriterLabel label,
      string queueName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long subtractBase = 0) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddLabelPointerRelativeToQueueFixup(
        patch,
        label,
        queueName,
        bytesPerUnit,
        offsetBias,
        subtractBase);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteComputedFixup(
      IntegerType integerType,
      WriterLabel startLabel,
      WriterLabel endLabel,
      ComputedFixupHandler computeValue) {
    var patch = this.ReservePatch(integerType);
    this.context_.AddComputedFixup(patch, startLabel, endLabel, computeValue);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteAndCopyTo(Stream stream)
    => this.CompleteAndCopyTo(new WritableStream(stream));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteAndCopyTo(ISizedWritableStream stream) {
    this.context_.ResolveAll(this.impl_);
    this.impl_.CompleteAndCopyTo(stream);
  }

  public Task CompleteAndCopyToAsync(Stream stream)
    => this.CompleteAndCopyToAsync(stream, CancellationToken.None);

  public Task CompleteAndCopyToAsync(
      Stream stream,
      CancellationToken cancellationToken) {
    cancellationToken.ThrowIfCancellationRequested();
    this.context_.ResolveAll(this.impl_);
    return this.impl_.CompleteAndCopyToAsync(stream, cancellationToken);
  }

  public Task CompleteAndCopyToAsync(ISizedWritableStream stream)
    => this.CompleteAndCopyToAsync(stream, CancellationToken.None);

  public Task CompleteAndCopyToAsync(
      ISizedWritableStream stream,
      CancellationToken cancellationToken) {
    cancellationToken.ThrowIfCancellationRequested();
    this.CompleteAndCopyTo(stream);
    return Task.CompletedTask;
  }
}