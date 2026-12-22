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

    var expectedDepth = this.transformWriteStack_?.Count ?? 0;
    this.BeginTransformWrite();
    try {
      scopedWrite();
      this.EndTransformWrite(transform);
    } catch {
      while ((this.transformWriteStack_?.Count ?? 0) > expectedDepth) {
        this.AbortTransformWrite();
      }
      throw;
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
  public void MarkLabel(string labelName)
    => this.Context_.MarkNamedLabel(SchemaKey.From(labelName), this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkLabel<TKey>(TKey labelKey) where TKey : unmanaged, Enum
    => this.Context_.MarkNamedLabel(SchemaKey.From(labelKey), this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void MarkLabel(SchemaKey labelKey)
    => this.Context_.MarkNamedLabel(labelKey, this.impl_.Position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabel(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelCore_(
        integerType, label, bytesPerUnit, offsetBias, pointerOrigin,
        hasNullValue: false, nullValue: 0, nullWhenEmpty: false);

  private void WritePointerToLabelCore_(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit,
      long offsetBias,
      long pointerOrigin,
      bool hasNullValue,
      long nullValue,
      bool nullWhenEmpty) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerFixup(
        patch, label, bytesPerUnit, offsetBias, pointerOrigin,
        hasNullValue, nullValue, nullWhenEmpty);
  }

  private void WritePointerToLabelSelfCore_(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit,
      long offsetBias,
      long pointerOrigin,
      bool hasNullValue,
      long nullValue,
      bool nullWhenEmpty) {
    var pointerAbsPos = this.impl_.Position;
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerRelativeToSelfFixup(
        patch, label, pointerAbsPos, bytesPerUnit, offsetBias, pointerOrigin,
        hasNullValue, nullValue, nullWhenEmpty);
  }

  private void WritePointerToLabelMemberCore_(
      IntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit,
      long offsetBias,
      long pointerOrigin,
      bool hasNullValue,
      long nullValue,
      bool nullWhenEmpty) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerRelativeToMemberFixup(
        patch, label, baseMemberPath, baseParentScopeHops,
        bytesPerUnit, offsetBias, pointerOrigin,
        hasNullValue, nullValue, nullWhenEmpty);
  }

  private void WritePointerToLabelAnchorCore_(
      IntegerType integerType,
      WriterLabel label,
      WriterLabel baseAnchorLabel,
      uint bytesPerUnit,
      long offsetBias,
      long pointerOrigin,
      bool hasNullValue,
      long nullValue,
      bool nullWhenEmpty) {
    var patch = this.ReservePatch(integerType);
    this.Context_.AddLabelPointerRelativeToLabelFixup(
        patch, label, baseAnchorLabel, bytesPerUnit, offsetBias, pointerOrigin,
        hasNullValue, nullValue, nullWhenEmpty);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabel(
      IntegerType integerType,
      string labelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabel(integerType, SchemaKey.From(labelName), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabel<TKey>(
      IntegerType integerType,
      TKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToLabel(integerType, SchemaKey.From(labelKey), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabel(
      IntegerType integerType,
      SchemaKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelCore_(
        integerType, this.Context_.GetOrCreateNamedLabel(labelKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelOrNull(
      IntegerType integerType,
      string labelName,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelOrNull(integerType, SchemaKey.From(labelName), nullValue, bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelOrNull<TKey>(
      IntegerType integerType,
      TKey labelKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToLabelOrNull(integerType, SchemaKey.From(labelKey), nullValue, bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelOrNull(
      IntegerType integerType,
      SchemaKey labelKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelCore_(
        integerType, this.Context_.GetOrCreateNamedLabel(labelKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelSelfCore_(
        integerType, label, bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      string labelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelRelativeToSelf(integerType, SchemaKey.From(labelName), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToSelf<TKey>(
      IntegerType integerType,
      TKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToLabelRelativeToSelf(integerType, SchemaKey.From(labelKey), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      SchemaKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelSelfCore_(
        integerType, this.Context_.GetOrCreateNamedLabel(labelKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelOrNullRelativeToSelf(
      IntegerType integerType,
      SchemaKey labelKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelSelfCore_(
        integerType, this.Context_.GetOrCreateNamedLabel(labelKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelMemberCore_(
        integerType, label, baseMemberPath, baseParentScopeHops,
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      string labelName,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelRelativeToMember(
        integerType, SchemaKey.From(labelName), baseMemberPath, baseParentScopeHops,
        bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToMember<TKey>(
      IntegerType integerType,
      TKey labelKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToLabelRelativeToMember(
        integerType, SchemaKey.From(labelKey), baseMemberPath, baseParentScopeHops,
        bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      SchemaKey labelKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelMemberCore_(
        integerType, this.Context_.GetOrCreateNamedLabel(labelKey),
        baseMemberPath, baseParentScopeHops, bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelOrNullRelativeToMember(
      IntegerType integerType,
      SchemaKey labelKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelMemberCore_(
        integerType, this.Context_.GetOrCreateNamedLabel(labelKey),
        baseMemberPath, baseParentScopeHops, bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToDeferred(
      IntegerType integerType,
      WriterLabel label,
      string deferredName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelRelativeToDeferred(
        integerType, label, SchemaKey.From(deferredName), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToDeferred<TKey>(
      IntegerType integerType,
      WriterLabel label,
      TKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToLabelRelativeToDeferred(
        integerType, label, SchemaKey.From(deferredKey), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToDeferred(
      IntegerType integerType,
      WriterLabel label,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType, label, this.Context_.GetDeferredStartLabel(deferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToDeferred(
      IntegerType integerType,
      SchemaKey labelKey,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetOrCreateNamedLabel(labelKey),
        this.Context_.GetDeferredStartLabel(deferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelOrNullRelativeToDeferred(
      IntegerType integerType,
      SchemaKey labelKey,
      SchemaKey deferredKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetOrCreateNamedLabel(labelKey),
        this.Context_.GetDeferredStartLabel(deferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToLabel(
      IntegerType integerType,
      WriterLabel label,
      string baseLabelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelRelativeToLabel(
        integerType, label, SchemaKey.From(baseLabelName), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToLabel<TKey>(
      IntegerType integerType,
      WriterLabel label,
      TKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToLabelRelativeToLabel(
        integerType, label, SchemaKey.From(baseLabelKey), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToLabel(
      IntegerType integerType,
      WriterLabel label,
      SchemaKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType, label, this.Context_.GetOrCreateNamedLabel(baseLabelKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetLabelKey,
      SchemaKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetOrCreateNamedLabel(targetLabelKey),
        this.Context_.GetOrCreateNamedLabel(baseLabelKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToLabelOrNullRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetLabelKey,
      SchemaKey baseLabelKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetOrCreateNamedLabel(targetLabelKey),
        this.Context_.GetOrCreateNamedLabel(baseLabelKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferred(
      IntegerType integerType,
      string deferredName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToDeferred(integerType, SchemaKey.From(deferredName), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferred<TKey>(
      IntegerType integerType,
      TKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToDeferred(integerType, SchemaKey.From(deferredKey), bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferred(
      IntegerType integerType,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelCore_(
        integerType, this.Context_.GetDeferredStartLabel(deferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredOrNull(
      IntegerType integerType,
      string deferredName,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToDeferredOrNull(
        integerType, SchemaKey.From(deferredName), nullWhenEmpty, nullValue, bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredOrNull<TKey>(
      IntegerType integerType,
      TKey deferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum
    => this.WritePointerToDeferredOrNull(
        integerType, SchemaKey.From(deferredKey), nullWhenEmpty, nullValue, bytesPerUnit, offsetBias, pointerOrigin);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredOrNull(
      IntegerType integerType,
      SchemaKey deferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelCore_(
        integerType, this.Context_.GetDeferredStartLabel(deferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, nullWhenEmpty);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredRelativeToSelf(
      IntegerType integerType,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelSelfCore_(
        integerType, this.Context_.GetDeferredStartLabel(deferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredOrNullRelativeToSelf(
      IntegerType integerType,
      SchemaKey deferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelSelfCore_(
        integerType, this.Context_.GetDeferredStartLabel(deferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, nullWhenEmpty);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredRelativeToMember(
      IntegerType integerType,
      SchemaKey deferredKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelMemberCore_(
        integerType, this.Context_.GetDeferredStartLabel(deferredKey),
        baseMemberPath, baseParentScopeHops, bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredOrNullRelativeToMember(
      IntegerType integerType,
      SchemaKey deferredKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelMemberCore_(
        integerType, this.Context_.GetDeferredStartLabel(deferredKey),
        baseMemberPath, baseParentScopeHops, bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, nullWhenEmpty);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredRelativeToDeferred(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseDeferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetDeferredStartLabel(targetDeferredKey),
        this.Context_.GetDeferredStartLabel(baseDeferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredOrNullRelativeToDeferred(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseDeferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetDeferredStartLabel(targetDeferredKey),
        this.Context_.GetDeferredStartLabel(baseDeferredKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, nullWhenEmpty);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetDeferredStartLabel(targetDeferredKey),
        this.Context_.GetOrCreateNamedLabel(baseLabelKey),
        bytesPerUnit, offsetBias, pointerOrigin, false, 0, false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePointerToDeferredOrNullRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseLabelKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
    => this.WritePointerToLabelAnchorCore_(
        integerType,
        this.Context_.GetDeferredStartLabel(targetDeferredKey),
        this.Context_.GetOrCreateNamedLabel(baseLabelKey),
        bytesPerUnit, offsetBias, pointerOrigin, true, nullValue, nullWhenEmpty);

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