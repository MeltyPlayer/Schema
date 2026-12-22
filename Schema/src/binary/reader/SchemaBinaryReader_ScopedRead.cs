using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using schema.util.streams;


namespace schema.binary;

public partial class SchemaBinaryReader {
  private readonly struct TransformReadFrame(
      ISeekableReadableStream? baseStream,
      Stream? rawStream,
      bool isSeekable,
      byte[] windowArray,
      int windowStartIndex,
      long windowBaseAbsPos,
      int windowPos,
      int windowValidEnd,
      int windowAvailableEnd,
      bool isArrayBacked,
      byte[]? readAheadBuf,
      ReadOnlyMemory<byte> directMemory,
      bool hasDirectMemory,
      long totalLength,
      long currentBaseOffset,
      long currentScopeOffset,
      long currentScopeEnd,
      int positionStackCount,
      int currentScopeMinPositionStackCount,
      Stack<long>? positionStack,
      Stack<(int positionStackLength, long offset, long length)>? scopedReadStack,
      Dictionary<(long AbsolutePosition, Type TargetType), object>? prevSharedObjects,
      ISeekableReadableStream? subStream,
      MemoryStream? ownedStream,
      PooledByteBufferWriter? ownedPooledWriter,
      Endianness currentEndianness,
      bool isOppositeEndianness,
      Stack<(EndiannessSource Source, Endianness Endianness)?>? endiannessStack,
      (EndiannessSource Source, Endianness Endianness)? currentEndiannessFrame) {
    public ISeekableReadableStream? BaseStream { get; } = baseStream;
    public Stream? RawStream { get; } = rawStream;
    public bool IsSeekable { get; } = isSeekable;
    public byte[] WindowArray { get; } = windowArray;
    public int WindowStartIndex { get; } = windowStartIndex;
    public long WindowBaseAbsPos { get; } = windowBaseAbsPos;
    public int WindowPos { get; } = windowPos;
    public int WindowValidEnd { get; } = windowValidEnd;
    public int WindowAvailableEnd { get; } = windowAvailableEnd;
    public bool IsArrayBacked { get; } = isArrayBacked;
    public byte[]? ReadAheadBuf { get; } = readAheadBuf;
    public ReadOnlyMemory<byte> DirectMemory { get; } = directMemory;
    public bool HasDirectMemory { get; } = hasDirectMemory;
    public long TotalLength { get; } = totalLength;
    public long CurrentBaseOffset { get; } = currentBaseOffset;
    public long CurrentScopeOffset { get; } = currentScopeOffset;
    public long CurrentScopeEnd { get; } = currentScopeEnd;
    public int PositionStackCount { get; } = positionStackCount;
    public int CurrentScopeMinPositionStackCount { get; } = currentScopeMinPositionStackCount;
    public Stack<long>? PositionStack { get; } = positionStack;
    public Stack<(int positionStackLength, long offset, long length)>? ScopedReadStack { get; } = scopedReadStack;
    public Dictionary<(long AbsolutePosition, Type TargetType), object>? PrevSharedObjects { get; } = prevSharedObjects;
    public ISeekableReadableStream? SubStream { get; } = subStream;
    public MemoryStream? OwnedStream { get; } = ownedStream;
    public PooledByteBufferWriter? OwnedPooledWriter { get; } = ownedPooledWriter;
    public Endianness CurrentEndianness { get; } = currentEndianness;
    public bool IsOppositeEndianness { get; } = isOppositeEndianness;
    public Stack<(EndiannessSource Source, Endianness Endianness)?>? EndiannessStack { get; } = endiannessStack;
    public (EndiannessSource Source, Endianness Endianness)? CurrentEndiannessFrame { get; } = currentEndiannessFrame;
  }

  private const int MAX_POOLED_TRANSFORM_WRITER_BYTES_ = 1024 * 1024;
  private Stack<TransformReadFrame>? transformReadStack_;
  private PooledByteBufferWriter? pooledTransformWriter_;

  internal void ReadUnboundedToPooled_(PooledByteBufferWriter dst) {
    while (!this.Eof) {
      var avail = this.windowAvailableEnd_ - this.windowPos_;
      if (avail > 0) {
        var span = dst.GetSpan(avail);
        new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, avail)
            .CopyTo(span);
        dst.Advance(avail);
        this.windowPos_ += avail;
      } else if (this.hasDirectMemory_) {
        var directRem = (int) Math.Min(
            int.MaxValue,
            this.currentScopeEnd_ - this.windowPos_);
        if (directRem <= 0) {
          break;
        }
        var span = dst.GetSpan(directRem);
        this.directMemory_.Span.Slice(this.windowPos_, directRem).CopyTo(span);
        dst.Advance(directRem);
        this.windowPos_ += directRem;
      }
    }
  }

  public void BeginTransformRead(BinaryTransformHandler transform) {
    if (transform == null) {
      throw new ArgumentNullException(nameof(transform));
    }

    var decodedWriter = this.pooledTransformWriter_;
    this.pooledTransformWriter_ = null;
    if (decodedWriter != null) {
      decodedWriter.Reset();
    } else {
      decodedWriter = new PooledByteBufferWriter();
    }
    var pushed = false;
    try {
      if (this.IsUnboundedNonSeekableScope_) {
        using var unboundedSrc = new PooledByteBufferWriter();
        this.ReadUnboundedToPooled_(unboundedSrc);
        transform(
            unboundedSrc.WrittenCount == 0
                ? ReadOnlySpan<byte>.Empty
                : unboundedSrc.WrittenSpan,
            decodedWriter);
      } else {
        var remaining = checked((int) (this.Length - this.Position));
        var pos = this.windowPos_;
        if (remaining <= 0) {
          transform(ReadOnlySpan<byte>.Empty, decodedWriter);
        } else if (this.windowAvailableEnd_ - pos >= remaining) {
          this.windowPos_ = pos + remaining;
          transform(
              new ReadOnlySpan<byte>(this.windowArray_, pos, remaining),
              decodedWriter);
        } else if (this.hasDirectMemory_) {
          this.windowPos_ = pos + remaining;
          transform(
              this.directMemory_.Span.Slice(pos, remaining),
              decodedWriter);
        } else if (remaining <= 4096) {
          Span<byte> buf = stackalloc byte[remaining];
          this.ReadBytes(buf);
          transform(buf, decodedWriter);
        } else {
          var rented = ArrayPool<byte>.Shared.Rent(remaining);
          try {
            var slice = rented.AsSpan(0, remaining);
            this.ReadBytes(slice);
            transform(slice, decodedWriter);
          } finally {
            ArrayPool<byte>.Shared.Return(rented);
          }
        }
      }

      this.PushArraySubFrame_(
          decodedWriter.Buffer,
          0,
          decodedWriter.WrittenCount,
          decodedWriter);
      pushed = true;
    } finally {
      if (!pushed) {
        this.ReturnTransformWriter_(decodedWriter);
      }
    }
  }

  private void ReturnTransformWriter_(PooledByteBufferWriter? writer) {
    if (writer == null) {
      return;
    }

    writer.Reset();
    if (writer.Buffer.Length <= MAX_POOLED_TRANSFORM_WRITER_BYTES_ &&
        this.pooledTransformWriter_ == null) {
      this.pooledTransformWriter_ = writer;
    } else {
      writer.Dispose();
    }
  }

  public void EndTransformRead() {
    if (this.transformReadStack_ == null || this.transformReadStack_.Count == 0) {
      throw new InvalidOperationException("No matching BeginTransformRead call.");
    }

    var frame = this.transformReadStack_.Pop();
    if (this.readAheadBuf_ != null) {
      ArrayPool<byte>.Shared.Return(this.readAheadBuf_);
    }

    if (this.context_ != null) {
      this.context_.SwapSharedObjects(frame.PrevSharedObjects);
    }

    this.baseStream_ = frame.BaseStream;
    this.rawStream_ = frame.RawStream;
    this.isSeekable_ = frame.IsSeekable;
    this.windowArray_ = frame.WindowArray;
    this.windowStartIndex_ = frame.WindowStartIndex;
    this.windowBaseAbsPos_ = frame.WindowBaseAbsPos;
    this.windowPos_ = frame.WindowPos;
    this.windowValidEnd_ = frame.WindowValidEnd;
    this.windowAvailableEnd_ = frame.WindowAvailableEnd;
    this.isArrayBacked_ = frame.IsArrayBacked;
    this.readAheadBuf_ = frame.ReadAheadBuf;
    this.directMemory_ = frame.DirectMemory;
    this.hasDirectMemory_ = frame.HasDirectMemory;
    this.totalLength_ = frame.TotalLength;
    this.currentBaseOffset_ = frame.CurrentBaseOffset;
    this.currentScopeOffset_ = frame.CurrentScopeOffset;
    this.currentScopeEnd_ = frame.CurrentScopeEnd;
    this.positionStackCount_ = frame.PositionStackCount;
    this.currentScopeMinPositionStackCount_ = frame.CurrentScopeMinPositionStackCount;
    this.positionStack_ = frame.PositionStack;
    this.scopedReadStack_ = frame.ScopedReadStack;
    this.currentEndianness_ = frame.CurrentEndianness;
    this.isOppositeEndianness_ = frame.IsOppositeEndianness;
    this.endiannessStack_ = frame.EndiannessStack;
    this.currentEndiannessFrame_ = frame.CurrentEndiannessFrame;

    frame.SubStream?.Dispose();
    frame.OwnedStream?.Dispose();
    this.ReturnTransformWriter_(frame.OwnedPooledWriter);
  }

  private void PushArraySubFrame_(
      byte[] buffer,
      int startOffset,
      int count,
      PooledByteBufferWriter ownedPooledWriter) {
    this.PushTransformFrameState_(subStream: null, ownedStream: null, ownedPooledWriter);
    this.baseStream_ = null;
    this.rawStream_ = null;
    this.InitArrayWindow_(buffer, startOffset, count, 0);
  }

  private void PushSubStream_(Stream stream, MemoryStream? ownedStream) {
    this.PushTransformFrameState_(
        subStream: null,
        ownedStream,
        ownedPooledWriter: null);
    this.InitFromRawStream_(stream);
  }

  private void PushTransformFrameState_(
      ISeekableReadableStream? subStream,
      MemoryStream? ownedStream,
      PooledByteBufferWriter? ownedPooledWriter) {
    var prevSharedObjects = this.context_?.SwapSharedObjects();
    this.transformReadStack_ ??= new Stack<TransformReadFrame>();
    this.transformReadStack_.Push(new TransformReadFrame(
        this.baseStream_,
        this.rawStream_,
        this.isSeekable_,
        this.windowArray_,
        this.windowStartIndex_,
        this.windowBaseAbsPos_,
        this.windowPos_,
        this.windowValidEnd_,
        this.windowAvailableEnd_,
        this.isArrayBacked_,
        this.readAheadBuf_,
        this.directMemory_,
        this.hasDirectMemory_,
        this.totalLength_,
        this.currentBaseOffset_,
        this.currentScopeOffset_,
        this.currentScopeEnd_,
        this.positionStackCount_,
        this.currentScopeMinPositionStackCount_,
        this.positionStack_,
        this.scopedReadStack_,
        prevSharedObjects,
        subStream,
        ownedStream,
        ownedPooledWriter,
        this.currentEndianness_,
        this.isOppositeEndianness_,
        this.endiannessStack_,
        this.currentEndiannessFrame_));

    this.readAheadBuf_ = null;
    this.directMemory_ = default;
    this.hasDirectMemory_ = false;
    this.positionStack_ = null;
    this.scopedReadStack_ = null;
    this.endiannessStack_ = null;
    this.positionStackCount_ = 1;
    this.currentScopeMinPositionStackCount_ = 1;
  }

  private void BeginTransformedStreamRead_(Stream transformedStream) {
    if (transformedStream == null) {
      throw new ArgumentNullException(nameof(transformedStream));
    }

    MemoryStream? bufferedCopy = null;
    Stream seekable;
    if (transformedStream.CanSeek) {
      seekable = transformedStream;
    } else {
      bufferedCopy = new MemoryStream();
      transformedStream.CopyTo(bufferedCopy);
      bufferedCopy.Position = 0;
      seekable = bufferedCopy;
    }

    this.PushSubStream_(seekable, bufferedCopy);
  }

  public void ScopedRead(Stream transformedStream, Action scopedRead) {
    this.BeginTransformedStreamRead_(transformedStream);
    try {
      scopedRead();
    } finally {
      this.EndTransformRead();
    }
  }

  public T ScopedRead<T>(Stream transformedStream, Func<T> scopedRead) {
    this.BeginTransformedStreamRead_(transformedStream);
    try {
      return scopedRead();
    } finally {
      this.EndTransformRead();
    }
  }

  public void ScopedRead(long len, Action scopedRead) {
    var endPosition = this.BeginScopedRead(len);
    try {
      scopedRead();
    } finally {
      this.EndScopedRead();
    }
    this.Position = endPosition;
  }

  public T ScopedRead<T>(long len, Func<T> scopedRead) {
    var endPosition = this.BeginScopedRead(len);
    T result;
    try {
      result = scopedRead();
    } finally {
      this.EndScopedRead();
    }
    this.Position = endPosition;
    return result;
  }

  public void ScopedReadAt(long position, long len, Action scopedRead) {
    var tempPos = this.Position;
    var pushed = false;

    try {
      this.Position = position;

      this.PushScopedReadAbsolute_(this.currentBaseOffset_ + position, len);
      pushed = true;
      scopedRead();
    } finally {
      if (pushed) {
        this.PopScopedRead_();
      }
      this.Position = tempPos;
    }
  }

  public void ScopedReadAt(long position, Action scopedRead) {
    var tempPos = this.Position;
    try {
      this.Position = position;
      scopedRead();
    } finally {
      this.Position = tempPos;
    }
  }

  public T ScopedReadAt<T>(long position, long len, Func<T> scopedRead) {
    var tempPos = this.Position;
    var pushed = false;

    try {
      this.Position = position;

      this.PushScopedReadAbsolute_(this.currentBaseOffset_ + position, len);
      pushed = true;
      return scopedRead();
    } finally {
      if (pushed) {
        this.PopScopedRead_();
      }
      this.Position = tempPos;
    }
  }

  public T ScopedReadAt<T>(long position, Func<T> scopedRead) {
    var tempPos = this.Position;
    try {
      this.Position = position;
      return scopedRead();
    } finally {
      this.Position = tempPos;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long BeginScopedRead(long len) {
    var basePos = this.Position;
    this.PushScopedReadAbsolute_(this.currentBaseOffset_ + basePos, len);
    return this.currentScopeEnd_ - this.currentBaseOffset_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void EndScopedRead() => this.PopScopedRead_();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ScopedReadGuard EnterScopedRead(long len) => new(this, len);

  public void ScopedRead(
      BinaryTransformHandler transform,
      Action scopedRead) {
    this.BeginTransformRead(transform);
    try {
      scopedRead();
    } finally {
      this.EndTransformRead();
    }
  }

  public T ScopedRead<T>(
      BinaryTransformHandler transform,
      Func<T> scopedRead) {
    this.BeginTransformRead(transform);
    try {
      return scopedRead();
    } finally {
      this.EndTransformRead();
    }
  }

  public readonly ref struct ScopedReadGuard {
    private readonly SchemaBinaryReader reader_;
    private readonly long endPosition_;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ScopedReadGuard(SchemaBinaryReader reader, long len) {
      this.reader_ = reader;
      this.endPosition_ = reader.BeginScopedRead(len);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() {
      this.reader_.EndScopedRead();
      this.reader_.Position = this.endPosition_;
    }
  }
}
