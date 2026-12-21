using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using schema.binary.io;
using schema.util.streams;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long ScopedWrite(Action scopedWrite)
    => this.impl_.ScopedWrite(scopedWrite);

  private Stack<(DelayedContentOutputStream Impl, WriteContext? Context, int PendingUntrackedPushDepth)>?
      transformWriteStack_;
  private (DelayedContentOutputStream Impl, WriteContext? Context)?
      pooledTransformChild_;
  private PooledByteBufferWriter? pooledTransformEncodedWriter_;

  public void BeginTransformWrite() {
    this.transformWriteStack_ ??=
        new Stack<(DelayedContentOutputStream, WriteContext?, int)>();
    this.transformWriteStack_.Push(
        (this.impl_, this.context_, this.pendingUntrackedPushDepth_));
    this.pendingUntrackedPushDepth_ = 0;
    var endianness = this.impl_.Endianness;
    var provided = this.context_?.RawProvided;
    if (this.pooledTransformChild_ is { } cached) {
      this.pooledTransformChild_ = null;
      cached.Impl.Reset(endianness);
      if (cached.Context != null) {
        cached.Context.Reset(provided);
      } else if (provided != null) {
        cached = (cached.Impl, new WriteContext(provided));
      }
      this.impl_ = cached.Impl;
      this.context_ = cached.Context;
    } else {
      this.impl_ = new DelayedContentOutputStream(endianness);
      this.context_ = provided != null ? new WriteContext(provided) : null;
    }
  }

  public void EndTransformWrite(BinaryTransformHandler transform) {
    if (transform == null) {
      throw new ArgumentNullException(nameof(transform));
    }
    if (this.transformWriteStack_ == null ||
        this.transformWriteStack_.Count == 0) {
      throw new InvalidOperationException("No matching BeginTransformWrite call.");
    }

    var childImpl = this.impl_;
    var childContext = this.context_;
    var (prevImpl, prevContext, prevPendingDepth) = this.transformWriteStack_.Pop();
    this.impl_ = prevImpl;
    this.context_ = prevContext;
    this.pendingUntrackedPushDepth_ = prevPendingDepth;
    var encodedWriter = this.pooledTransformEncodedWriter_;
    this.pooledTransformEncodedWriter_ = null;
    encodedWriter ??= new PooledByteBufferWriter();
    encodedWriter.Reset();
    var returnChildToPool = false;
    try {
      childContext?.ResolveAll(childImpl);
      returnChildToPool = this.pooledTransformChild_ == null;
      childImpl.CompleteToTransformWriter(
          transform,
          encodedWriter,
          keepFirstChunk: returnChildToPool);
      prevImpl.WriteBytes(encodedWriter.WrittenSpan);
    } finally {
      encodedWriter.Reset();
      if (this.pooledTransformEncodedWriter_ == null) {
        this.pooledTransformEncodedWriter_ = encodedWriter;
      } else {
        encodedWriter.Dispose();
      }
      if (returnChildToPool && this.pooledTransformChild_ == null) {
        this.pooledTransformChild_ = (childImpl, childContext);
      } else {
        childImpl.Dispose();
      }
    }
  }

  public void AbortTransformWrite() {
    if (this.transformWriteStack_ == null ||
        this.transformWriteStack_.Count == 0) {
      return;
    }

    var childImpl = this.impl_;
    var childContext = this.context_;
    var (prevImpl, prevContext, prevPendingDepth) = this.transformWriteStack_.Pop();
    this.impl_ = prevImpl;
    this.context_ = prevContext;
    this.pendingUntrackedPushDepth_ = prevPendingDepth;
    if (this.pooledTransformChild_ == null) {
      childImpl.Reset(prevImpl.Endianness);
      childContext?.Reset(null);
      this.pooledTransformChild_ = (childImpl, childContext);
    } else {
      childImpl.Dispose();
    }
  }

  public void ScopedWrite(
      BinaryTransformHandler transform,
      Action scopedWrite) {
    if (transform == null) {
      throw new ArgumentNullException(nameof(transform));
    }
    if (scopedWrite == null) {
      throw new ArgumentNullException(nameof(scopedWrite));
    }

    this.BeginTransformWrite();
    var committed = false;
    try {
      scopedWrite();
      this.EndTransformWrite(transform);
      committed = true;
    } finally {
      if (!committed) {
        this.AbortTransformWrite();
      }
    }
  }

  public void ScopedWrite(Stream transformedStream, Action scopedWrite) {
    if (transformedStream == null) {
      throw new ArgumentNullException(nameof(transformedStream));
    }
    if (!transformedStream.CanWrite) {
      throw new ArgumentException("Stream must be writable.", nameof(transformedStream));
    }
    if (scopedWrite == null) {
      throw new ArgumentNullException(nameof(scopedWrite));
    }

    var childImpl = new DelayedContentOutputStream(this.impl_.Endianness);
    var provided = this.context_?.RawProvided;
    var childContext = provided != null ? new WriteContext(provided) : null;
    var prevImpl = this.impl_;
    var prevContext = this.context_;
    var prevPendingDepth = this.pendingUntrackedPushDepth_;
    try {
      this.impl_ = childImpl;
      this.context_ = childContext;
      this.pendingUntrackedPushDepth_ = 0;
      scopedWrite();
      this.context_?.ResolveAll(childImpl);
      childImpl.CompleteAndCopyToStream(transformedStream);
    } finally {
      this.impl_ = prevImpl;
      this.context_ = prevContext;
      this.pendingUntrackedPushDepth_ = prevPendingDepth;
      childImpl.Dispose();
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetLocalPosition()
    => this.context_?.GetLocalPosition(this.impl_.Position) ?? this.impl_.Position;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetLocalPosition(long absolutePosition)
    => this.context_?.GetLocalPosition(absolutePosition) ?? absolutePosition;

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
  public WriterLabel CreateLabel() => this.Context_.CreateLabel();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkLabel(WriterLabel label)
    => this.Context_.MarkLabel(label, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabel(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerFixup(patch, label, bytesPerUnit, offsetBias, pointerOrigin);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0) {
    var pointerAbsPos = this.impl_.Position;
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerRelativeToSelfFixup(
        patch,
        label,
        pointerAbsPos,
        bytesPerUnit,
        offsetBias,
        pointerOrigin);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerRelativeToMemberFixup(
        patch,
        label,
        baseMemberPath,
        baseParentScopeHops,
        bytesPerUnit,
        offsetBias,
        pointerOrigin);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToQueue(
      IntegerType integerType,
      WriterLabel label,
      string queueName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelRelativeToQueue(
        integerType,
        label,
        SchemaKey.From(queueName),
        bytesPerUnit,
        offsetBias,
        pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToQueue<TKey>(
      IntegerType integerType,
      WriterLabel label,
      TKey queueKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToLabelRelativeToQueue(
        integerType,
        label,
        SchemaKey.From(queueKey),
        bytesPerUnit,
        offsetBias,
        pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToQueue(
      IntegerType integerType,
      WriterLabel label,
      SchemaKey queueKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerRelativeToQueueFixup(
        patch,
        label,
        queueKey,
        bytesPerUnit,
        offsetBias,
        pointerOrigin);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteComputedFixup(
      IntegerType integerType,
      WriterLabel startLabel,
      WriterLabel endLabel,
      ComputedFixupHandler computeValue) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddComputedFixup(patch, startLabel, endLabel, computeValue);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteComputedFixupRelativeToScope(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      ComputedFixupHandler computeValue,
      string? endMemberPath = null,
      int endParentScopeHops = 0) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddMemberComputedFixup(
        patch,
        targetMemberPath,
        targetParentScopeHops,
        computeValue,
        endMemberPath,
        endParentScopeHops);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteAndCopyTo(Stream stream) {
    if (stream == null) {
      throw new ArgumentNullException(nameof(stream));
    }
    if (!stream.CanWrite) {
      throw new ArgumentException("Stream must be writable.", nameof(stream));
    }

    this.context_?.ResolveAll(this.impl_);
    this.impl_.CompleteAndCopyToStream(stream);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteAndCopyTo(IBufferWriter<byte> destination) {
    if (destination == null) {
      throw new ArgumentNullException(nameof(destination));
    }

    this.context_?.ResolveAll(this.impl_);
    this.impl_.CompleteAndCopyTo(destination);
  }

  public byte[] ToArray() {
    this.context_?.ResolveAll(this.impl_);
    return this.impl_.ToArray();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void CompleteAndCopyTo(ISizedWritableStream stream) {
    if (stream == null) {
      throw new ArgumentNullException(nameof(stream));
    }

    this.context_?.ResolveAll(this.impl_);
    this.impl_.CompleteAndCopyTo(stream);
  }

  public Task CompleteAndCopyToAsync(Stream stream)
    => this.CompleteAndCopyToAsync(stream, CancellationToken.None);

  public Task CompleteAndCopyToAsync(
      Stream stream,
      CancellationToken cancellationToken) {
    if (stream == null) {
      throw new ArgumentNullException(nameof(stream));
    }
    if (!stream.CanWrite) {
      throw new ArgumentException("Stream must be writable.", nameof(stream));
    }

    cancellationToken.ThrowIfCancellationRequested();
    this.context_?.ResolveAll(this.impl_);
    return this.impl_.CompleteAndCopyToAsync(stream, cancellationToken);
  }

  public Task CompleteAndCopyToAsync(ISizedWritableStream stream)
    => this.CompleteAndCopyToAsync(stream, CancellationToken.None);

  public Task CompleteAndCopyToAsync(
      ISizedWritableStream stream,
      CancellationToken cancellationToken) {
    if (stream == null) {
      throw new ArgumentNullException(nameof(stream));
    }

    cancellationToken.ThrowIfCancellationRequested();
    this.CompleteAndCopyTo(stream);
    return Task.CompletedTask;
  }
}