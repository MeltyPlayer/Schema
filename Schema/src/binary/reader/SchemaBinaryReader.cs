using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using CommunityToolkit.HighPerformance;

using schema.util.asserts;
using schema.util.streams;


namespace schema.binary;

public sealed partial class SchemaBinaryReader : IBinaryReader {
  private const int READ_AHEAD_BUFFER_SIZE_ = 8192;

  private bool disposed_;

  private ISeekableReadableStream? baseStream_;

  private byte[]? windowArray_;
  private int windowStartIndex_;
  private long windowStartAbsPos_;
  private int windowPos_;
  private int windowValidLen_;
  private int windowAvailableEnd_;
  private bool isArrayBacked_;
  private byte[]? readAheadBuf_;
  private ReadOnlyMemory<byte> directMemory_;
  private bool hasDirectMemory_;

  private long totalLength_;
  private long currentBaseOffset_;
  private long currentScopeOffset_;
  private long currentScopeEnd_;
  private int positionStackCount_ = 1;
  private int currentScopeMinPositionStackCount_ = 1;
  private Stack<long>? positionStack_;
  private Stack<(int positionStackLength, long offset, long length)>?
      scopedReadStack_;

  private (EndiannessSource Source, Endianness Endianness)?
      currentEndiannessFrame_;
  private Stack<(EndiannessSource Source, Endianness Endianness)?>?
      endiannessStack_;
  private Endianness currentEndianness_;
  private bool isOppositeEndianness_;

  private ReadContext? context_;
  private SchemaValidationOptions validationOptions_ = SchemaValidationOptions.Default;
  private bool leaveOpen_;
  private bool isSeekable_ = true;

  public SchemaValidationOptions ValidationOptions => this.validationOptions_;

  public SchemaBinaryReader(byte[] data)
      : this(data ?? throw new ArgumentNullException(nameof(data)),
             (Endianness?) null,
             SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(byte[] data, SchemaValidationOptions validationOptions)
      : this(data ?? throw new ArgumentNullException(nameof(data)),
             (Endianness?) null,
             validationOptions) { }

  public SchemaBinaryReader(byte[] data, Endianness endianness)
      : this(data ?? throw new ArgumentNullException(nameof(data)),
             (Endianness?) endianness,
             SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(byte[] data,
                            Endianness endianness,
                            SchemaValidationOptions validationOptions)
      : this(data ?? throw new ArgumentNullException(nameof(data)),
             (Endianness?) endianness,
             validationOptions) { }

  private SchemaBinaryReader(byte[] data,
                             Endianness? endianness,
                             SchemaValidationOptions validationOptions) {
    this.validationOptions_ = validationOptions ?? throw new ArgumentNullException(nameof(validationOptions));
    this.InitEndianness_(endianness);
    this.InitArrayWindow_(data, 0, data.Length, 0);
  }

  public SchemaBinaryReader(ReadOnlyMemory<byte> data)
      : this(data, (Endianness?) null, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(ReadOnlyMemory<byte> data,
                            SchemaValidationOptions validationOptions)
      : this(data, (Endianness?) null, validationOptions) { }

  public SchemaBinaryReader(ReadOnlyMemory<byte> data, Endianness endianness)
      : this(data, (Endianness?) endianness, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(ReadOnlyMemory<byte> data,
                            Endianness endianness,
                            SchemaValidationOptions validationOptions)
      : this(data, (Endianness?) endianness, validationOptions) { }

  private SchemaBinaryReader(ReadOnlyMemory<byte> data,
                             Endianness? endianness,
                             SchemaValidationOptions validationOptions) {
    this.validationOptions_ = validationOptions ?? throw new ArgumentNullException(nameof(validationOptions));
    this.InitEndianness_(endianness);
    if (MemoryMarshal.TryGetArray(data, out var segment) &&
        segment.Array != null) {
      this.InitArrayWindow_(segment.Array, segment.Offset, segment.Count, 0);
    } else {
      this.directMemory_ = data;
      this.hasDirectMemory_ = true;
      this.totalLength_ = data.Length;
      this.currentScopeEnd_ = data.Length;
      this.windowAvailableEnd_ = data.Length;
    }
  }

  public SchemaBinaryReader(Stream baseStream)
      : this(baseStream, null, false, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(Stream baseStream,
                            SchemaValidationOptions validationOptions)
      : this(baseStream, null, false, validationOptions) { }

  public SchemaBinaryReader(Stream baseStream, bool leaveOpen)
      : this(baseStream, null, leaveOpen, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(Stream baseStream,
                            bool leaveOpen,
                            SchemaValidationOptions validationOptions)
      : this(baseStream, null, leaveOpen, validationOptions) { }

  public SchemaBinaryReader(Stream baseStream, Endianness endianness)
      : this(baseStream, (Endianness?) endianness, false, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(Stream baseStream,
                            Endianness endianness,
                            SchemaValidationOptions validationOptions)
      : this(baseStream, (Endianness?) endianness, false, validationOptions) { }

  public SchemaBinaryReader(Stream baseStream,
                            Endianness endianness,
                            bool leaveOpen)
      : this(baseStream, (Endianness?) endianness, leaveOpen, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(Stream baseStream,
                            Endianness endianness,
                            bool leaveOpen,
                            SchemaValidationOptions validationOptions)
      : this(baseStream, (Endianness?) endianness, leaveOpen, validationOptions) { }

  private SchemaBinaryReader(Stream baseStream,
                             Endianness? endianness,
                             bool leaveOpen,
                             SchemaValidationOptions validationOptions) {
    if (baseStream == null) {
      throw new ArgumentNullException(nameof(baseStream));
    }

    this.validationOptions_ = validationOptions ?? throw new ArgumentNullException(nameof(validationOptions));
    this.InitEndianness_(endianness);
    this.leaveOpen_ = leaveOpen;
    var readable = new ReadableStream(baseStream, leaveOpen, allowUnseekable: true);
    this.InitFromReadableStream_(readable, baseStream);
  }

  public SchemaBinaryReader(ISeekableReadableStream baseStream)
      : this(baseStream, (Endianness?) null, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(ISeekableReadableStream baseStream,
                            SchemaValidationOptions validationOptions)
      : this(baseStream, (Endianness?) null, validationOptions) { }

  public SchemaBinaryReader(ISeekableReadableStream baseStream,
                            Endianness endianness)
      : this(baseStream, (Endianness?) endianness, SchemaValidationOptions.Default) { }

  public SchemaBinaryReader(ISeekableReadableStream baseStream,
                            Endianness endianness,
                            SchemaValidationOptions validationOptions)
      : this(baseStream, (Endianness?) endianness, validationOptions) { }

  private SchemaBinaryReader(ISeekableReadableStream baseStream,
                             Endianness? endianness,
                             SchemaValidationOptions validationOptions) {
    if (baseStream == null) {
      throw new ArgumentNullException(nameof(baseStream));
    }

    this.validationOptions_ = validationOptions ?? throw new ArgumentNullException(nameof(validationOptions));
    this.InitEndianness_(endianness);
    this.InitFromReadableStream_(
        baseStream,
        (baseStream as ReadableStream)?.Impl);
  }

  private void InitArrayWindow_(
      byte[] array,
      int startOffset,
      int count,
      long initialAbsPos) {
    this.isSeekable_ = true;
    this.isArrayBacked_ = true;
    this.windowArray_ = array;
    this.windowStartIndex_ = startOffset;
    this.windowStartAbsPos_ = 0;
    this.windowPos_ = checked((int) initialAbsPos);
    this.windowValidLen_ = count;
    this.totalLength_ = count;
    this.currentBaseOffset_ = 0;
    this.currentScopeOffset_ = 0;
    this.currentScopeEnd_ = count;
    this.windowAvailableEnd_ = count;
  }

  private void InitFromReadableStream_(
      ISeekableReadableStream readable,
      Stream? rawStream) {
    this.baseStream_ = readable;
    this.isSeekable_ = rawStream?.CanSeek ?? true;
    if (this.isSeekable_ && readable is ReadableStream rs) {
      this.isSeekable_ = rs.CanSeek;
    }

    var initPos = this.isSeekable_ ? readable.Position : 0L;
    if (this.isSeekable_ &&
        rawStream is MemoryStream ms &&
        ms.TryGetBuffer(out var seg) &&
        seg.Array != null) {
      this.InitArrayWindow_(seg.Array, seg.Offset, seg.Count, initPos);
      return;
    }

    var len = this.isSeekable_ ? readable.Length : long.MaxValue;
    this.isArrayBacked_ = false;
    this.windowArray_ = null;
    this.windowStartIndex_ = 0;
    this.windowStartAbsPos_ = initPos;
    this.windowPos_ = 0;
    this.windowValidLen_ = 0;
    this.windowAvailableEnd_ = 0;
    this.totalLength_ = len;
    this.currentBaseOffset_ = 0;
    this.currentScopeOffset_ = 0;
    this.currentScopeEnd_ = len;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void RecomputeWindowAvailableEnd_() {
    var scopeRem = this.currentScopeEnd_ - this.windowStartAbsPos_;
    if (scopeRem <= 0) {
      this.windowAvailableEnd_ = 0;
    } else if (this.hasDirectMemory_) {
      this.windowAvailableEnd_ =
          (int) Math.Min(this.totalLength_, scopeRem);
    } else {
      this.windowAvailableEnd_ =
          (int) Math.Min(this.windowValidLen_, scopeRem);
    }
  }

  internal bool IsUnboundedNonSeekableScope_ {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => !this.isSeekable_ && this.currentScopeEnd_ == long.MaxValue;
  }

  internal long RemainingInCurrentScopeOrMax_ {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.IsUnboundedNonSeekableScope_
        ? long.MaxValue
        : Math.Max(0L, this.currentScopeEnd_ - this.AbsolutePositionInternal_);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void RefillWindowAtCurrentPos_() {
    if (this.baseStream_ == null) {
      return;
    }

    var curAbs = this.windowStartAbsPos_ + this.windowPos_;
    if (this.isSeekable_ &&
        curAbs != this.windowStartAbsPos_ + this.windowValidLen_) {
      this.baseStream_.Position = curAbs;
    }

    var buf = this.readAheadBuf_ ??=
        ArrayPool<byte>.Shared.Rent(READ_AHEAD_BUFFER_SIZE_);
    var toRead = this.totalLength_ == long.MaxValue
        ? READ_AHEAD_BUFFER_SIZE_
        : (int) Math.Min(
            READ_AHEAD_BUFFER_SIZE_,
            Math.Max(0L, this.totalLength_ - curAbs));

    this.windowArray_ = buf;
    this.windowStartIndex_ = 0;
    this.windowStartAbsPos_ = curAbs;
    this.windowPos_ = 0;
    this.windowValidLen_ = toRead > 0
        ? this.baseStream_.TryToReadIntoBuffer(buf.AsSpan(0, toRead))
        : 0;
    this.RecomputeWindowAvailableEnd_();
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  internal bool EnsureBufferedForPeek_(int neededBytes) {
    var avail = this.windowAvailableEnd_ - this.windowPos_;
    if (avail >= neededBytes) {
      return true;
    }

    if (this.baseStream_ == null ||
        this.isArrayBacked_ ||
        this.hasDirectMemory_ ||
        neededBytes > READ_AHEAD_BUFFER_SIZE_) {
      return false;
    }

    var curAbs = this.AbsolutePositionInternal_;
    var buf = this.readAheadBuf_ ??=
        ArrayPool<byte>.Shared.Rent(READ_AHEAD_BUFFER_SIZE_);

    // Compact any unread buffered bytes to the front of readAheadBuf_ before topping up.
    var tailCount = Math.Max(0, this.windowValidLen_ - this.windowPos_);
    if (tailCount > 0 && this.windowArray_ != null) {
      Buffer.BlockCopy(
          this.windowArray_,
          this.windowStartIndex_ + this.windowPos_,
          buf,
          0,
          tailCount);
    }

    this.windowArray_ = buf;
    this.windowStartIndex_ = 0;
    this.windowStartAbsPos_ = curAbs;
    this.windowPos_ = 0;
    this.windowValidLen_ = tailCount;

    var maxPossible = this.currentScopeEnd_ == long.MaxValue
        ? READ_AHEAD_BUFFER_SIZE_
        : (int) Math.Min(READ_AHEAD_BUFFER_SIZE_, Math.Max(0L, this.currentScopeEnd_ - curAbs));

    while (this.windowValidLen_ < neededBytes &&
           this.windowValidLen_ < maxPossible) {
      var read = this.baseStream_.TryToReadIntoBuffer(
          buf.AsSpan(this.windowValidLen_, maxPossible - this.windowValidLen_));
      if (read <= 0) {
        break;
      }
      this.windowValidLen_ += read;
    }

    this.RecomputeWindowAvailableEnd_();
    return this.windowAvailableEnd_ - this.windowPos_ >= neededBytes;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Close() => this.Dispose();

  public void Dispose() {
    if (this.disposed_) {
      return;
    }

    if (this.readAheadBuf_ != null) {
      ArrayPool<byte>.Shared.Return(this.readAheadBuf_);
      this.readAheadBuf_ = null;
    }

    if (this.baseStream_ != null && this.leaveOpen_ && this.isSeekable_) {
      this.baseStream_.Position = this.AbsolutePositionInternal_;
    }

    this.windowArray_ = null;
    this.baseStream_?.Dispose();
    this.disposed_ = true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void AssertCanReadElements_(long count, int bytesPerElement)
    => AssertCanReadElements_(this, count, bytesPerElement);

  internal static void AssertCanReadElements_(
      IBinaryReader br,
      long count,
      int bytesPerElement) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          "Element count cannot be negative.");
    }

    if (count == 0 || bytesPerElement <= 0) {
      return;
    }

    if (br is SchemaBinaryReader sbr && sbr.IsUnboundedNonSeekableScope_) {
      return;
    }

    var remaining = br.Length - br.Position;
    var safeRemaining = Math.Max(0, remaining);
    if (count > safeRemaining / bytesPerElement) {
      ThrowInsufficientElements_(br, count, bytesPerElement, safeRemaining);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowInsufficientElements_(
      IBinaryReader br,
      long count,
      int bytesPerElement,
      long safeRemaining)
    => Asserts.True(
        false,
        $"Attempted to read {count} element(s) of {bytesPerElement} byte(s) at position {br.Position}, but only {safeRemaining} byte(s) remain in current scope (length {br.Length}).");

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void AssertCanReadBytes_(long byteCount) {
    if (byteCount <= 0 || this.IsUnboundedNonSeekableScope_) {
      return;
    }

    var remaining = this.currentScopeEnd_ - this.AbsolutePositionInternal_;
    if (byteCount > remaining) {
      this.ThrowInsufficientBytes_(byteCount, remaining);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void ThrowInsufficientBytes_(long byteCount, long remaining)
    => Asserts.True(
        false,
        $"Attempted to read {byteCount} byte(s) at position {this.Position}, but only {Math.Max(0, remaining)} byte(s) remain in current scope (length {this.Length}).");

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FillBuffer(Span<byte> data, int stride) {
    this.ReadBytes(data);
    if (this.isOppositeEndianness_) {
      SpanElementReverser.ReverseElementsStatic(data, stride);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadIntoBuffer(Span<byte> dst) => this.ReadBytes(dst);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void ReadBytesCore_(Span<byte> dst) {
    if (dst.Length == 0) {
      return;
    }

    var pos = this.windowPos_;
    if (this.windowArray_ != null &&
        this.windowAvailableEnd_ - pos >= dst.Length) {
      new ReadOnlySpan<byte>(
              this.windowArray_,
              this.windowStartIndex_ + pos,
              dst.Length)
          .CopyTo(dst);
      this.windowPos_ = pos + dst.Length;
      return;
    }

    this.ReadBytesSlow_(dst);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void ReadBytesSlow_(Span<byte> dst) {
    this.AssertCanReadBytes_(dst.Length);

    if (this.hasDirectMemory_) {
      this.directMemory_.Span.Slice(this.windowPos_, dst.Length).CopyTo(dst);
      this.windowPos_ += dst.Length;
      return;
    }

    var offset = 0;
    var avail = Math.Max(0, this.windowAvailableEnd_ - this.windowPos_);
    if (avail > 0 && this.windowArray_ != null) {
      new ReadOnlySpan<byte>(
              this.windowArray_,
              this.windowStartIndex_ + this.windowPos_,
              avail)
          .CopyTo(dst);
      offset = avail;
      this.windowPos_ += avail;
    }

    var remaining = dst.Length - offset;
    if (remaining == 0) {
      return;
    }

    var curAbs = this.windowStartAbsPos_ + this.windowPos_;
    if (this.isSeekable_ &&
        (this.windowArray_ == null ||
         curAbs != this.windowStartAbsPos_ + this.windowValidLen_)) {
      this.baseStream_!.Position = curAbs;
    }

    if (remaining >= READ_AHEAD_BUFFER_SIZE_) {
      this.baseStream_!.ReadIntoBuffer(dst.Slice(offset));
      this.windowStartAbsPos_ = curAbs + remaining;
      this.windowPos_ = 0;
      this.windowValidLen_ = 0;
      this.windowAvailableEnd_ = 0;
      return;
    }

    while (offset < dst.Length) {
      this.RefillWindowAtCurrentPos_();
      var chunkAvail = Math.Min(
          dst.Length - offset,
          this.windowAvailableEnd_ - this.windowPos_);
      if (chunkAvail <= 0) {
        throw new EndOfStreamException();
      }

      new ReadOnlySpan<byte>(
              this.windowArray_!,
              this.windowStartIndex_ + this.windowPos_,
              chunkAvail)
          .CopyTo(dst.Slice(offset));
      this.windowPos_ += chunkAvail;
      offset += chunkAvail;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int TryToReadIntoBuffer(Span<byte> dst) {
    var remaining = this.currentScopeEnd_ - this.AbsolutePositionInternal_;
    if (remaining <= 0 || dst.Length == 0) {
      return 0;
    }

    var maxReadCount = (int) Math.Min(dst.Length, remaining);
    this.ReadBytesCore_(dst.Slice(0, maxReadCount));
    return maxReadCount;
  }
}