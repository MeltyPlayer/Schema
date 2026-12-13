using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

using schema.util.streams;


namespace schema.binary;

public partial class SchemaBinaryReader {
  public void ScopedRead(Stream transformedStream, Action scopedRead) {
    if (transformedStream == null) {
      throw new ArgumentNullException(nameof(transformedStream));
    }

    MemoryStream? bufferedCopy = null;
    ISeekableReadableStream subStream;
    if (transformedStream.CanSeek) {
      subStream = new ReadableStream(transformedStream, leaveOpen: true);
    } else {
      bufferedCopy = new MemoryStream();
      transformedStream.CopyTo(bufferedCopy);
      bufferedCopy.Position = 0;
      subStream = new ReadableStream(bufferedCopy, leaveOpen: true);
    }

    var prevBaseStream = this.baseStream_;
    var prevWindowArray = this.windowArray_;
    var prevWindowStartIndex = this.windowStartIndex_;
    var prevWindowStartAbsPos = this.windowStartAbsPos_;
    var prevWindowPos = this.windowPos_;
    var prevWindowValidLen = this.windowValidLen_;
    var prevWindowAvailableEnd = this.windowAvailableEnd_;
    var prevIsArrayBacked = this.isArrayBacked_;
    var prevReadAheadBuf = this.readAheadBuf_;
    var prevDirectMemory = this.directMemory_;
    var prevHasDirectMemory = this.hasDirectMemory_;
    var prevTotalLength = this.totalLength_;
    var prevBaseOffset = this.currentBaseOffset_;
    var prevScopeOffset = this.currentScopeOffset_;
    var prevScopeEnd = this.currentScopeEnd_;
    var prevPosStackCount = this.positionStackCount_;
    var prevScopeMinPosStackCount = this.currentScopeMinPositionStackCount_;
    var prevPosStack = this.positionStack_;
    var prevScopedReadStack = this.scopedReadStack_;
    var prevSharedObjects = this.context_?.SwapSharedObjects();

    try {
      this.readAheadBuf_ = null;
      this.directMemory_ = default;
      this.hasDirectMemory_ = false;
      this.positionStack_ = null;
      this.scopedReadStack_ = null;
      this.positionStackCount_ = 1;
      this.currentScopeMinPositionStackCount_ = 1;
      this.InitFromReadableStream_(
          subStream,
          (subStream as ReadableStream)?.Impl);
      scopedRead();
    } finally {
      if (this.readAheadBuf_ != null) {
        ArrayPool<byte>.Shared.Return(this.readAheadBuf_);
      }

      if (this.context_ != null) {
        this.context_.SwapSharedObjects(prevSharedObjects);
      }

      this.baseStream_ = prevBaseStream;
      this.windowArray_ = prevWindowArray;
      this.windowStartIndex_ = prevWindowStartIndex;
      this.windowStartAbsPos_ = prevWindowStartAbsPos;
      this.windowPos_ = prevWindowPos;
      this.windowValidLen_ = prevWindowValidLen;
      this.windowAvailableEnd_ = prevWindowAvailableEnd;
      this.isArrayBacked_ = prevIsArrayBacked;
      this.readAheadBuf_ = prevReadAheadBuf;
      this.directMemory_ = prevDirectMemory;
      this.hasDirectMemory_ = prevHasDirectMemory;
      this.totalLength_ = prevTotalLength;
      this.currentBaseOffset_ = prevBaseOffset;
      this.currentScopeOffset_ = prevScopeOffset;
      this.currentScopeEnd_ = prevScopeEnd;
      this.positionStackCount_ = prevPosStackCount;
      this.currentScopeMinPositionStackCount_ = prevScopeMinPosStackCount;
      this.positionStack_ = prevPosStack;
      this.scopedReadStack_ = prevScopedReadStack;

      subStream.Dispose();
      bufferedCopy?.Dispose();
    }
  }

  public T ScopedRead<T>(Stream transformedStream, Func<T> scopedRead) {
    T value = default!;
    this.ScopedRead(transformedStream, () => { value = scopedRead(); });
    return value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ScopedRead(long len, Action scopedRead) {
    var baseOffset = this.Position;
    this.ScopedReadAt(baseOffset, len, scopedRead);
    this.Position = baseOffset + len;
  }

  public T ScopedRead<T>(long len, Func<T> scopedRead) {
    T value = default!;
    this.ScopedRead(len, () => { value = scopedRead(); });
    return value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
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

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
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
    T value = default!;
    this.ScopedReadAt(position, len, () => { value = scopedRead(); });
    return value;
  }

  public T ScopedReadAt<T>(long position, Func<T> scopedRead) {
    T value = default!;
    this.ScopedReadAt(position, () => { value = scopedRead(); });
    return value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long BeginScopedRead(long len) {
    var basePos = this.Position;
    this.PushScopedReadAbsolute_(this.currentBaseOffset_ + basePos, len);
    return basePos + len;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void EndScopedRead() => this.PopScopedRead_();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ScopedReadGuard EnterScopedRead(long len) => new(this, len);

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
