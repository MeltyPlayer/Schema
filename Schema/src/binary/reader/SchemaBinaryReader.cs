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

#if NET8_0_OR_GREATER
public sealed partial class SchemaBinaryReader : IBinaryReader, ISchemaSpanReaderSource {
#else
public sealed partial class SchemaBinaryReader : IBinaryReader {
#endif
  private const int READ_AHEAD_BUFFER_SIZE_ = 8192;

  private bool disposed_;

  private ISeekableReadableStream? baseStream_;
  private Stream? rawStream_;

  private byte[] windowArray_ = Array.Empty<byte>();
  private int windowStartIndex_;
  private long windowBaseAbsPos_;
  private int windowPos_;
  private int windowValidEnd_;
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
  private System.Text.Encoding? cachedDecoderEncoding_;
  private System.Text.Decoder? cachedDecoder_;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private System.Text.Decoder GetCachedDecoder_(System.Text.Encoding encoding) {
    if (!ReferenceEquals(this.cachedDecoderEncoding_, encoding)) {
      this.cachedDecoderEncoding_ = encoding;
      this.cachedDecoder_ = encoding.GetDecoder();
    } else {
      this.cachedDecoder_!.Reset();
    }
    return this.cachedDecoder_;
  }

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
      this.InitDirectMemory_(data);
    }
  }

  private void InitDirectMemory_(ReadOnlyMemory<byte> data) {
    this.baseStream_ = null;
    this.rawStream_ = null;
    this.leaveOpen_ = false;
    this.isSeekable_ = true;
    this.isArrayBacked_ = false;
    this.directMemory_ = data;
    this.hasDirectMemory_ = true;
    this.windowArray_ = Array.Empty<byte>();
    this.windowStartIndex_ = 0;
    this.windowBaseAbsPos_ = 0;
    this.windowPos_ = 0;
    this.windowValidEnd_ = 0;
    this.windowAvailableEnd_ = 0;
    this.totalLength_ = data.Length;
    this.currentBaseOffset_ = 0;
    this.currentScopeOffset_ = 0;
    this.currentScopeEnd_ = data.Length;
  }

  public void Reset(
      byte[] data,
      Endianness? endianness = null,
      SchemaValidationOptions? validationOptions = null) {
    if (data == null) {
      throw new ArgumentNullException(nameof(data));
    }

    this.ResetCore_(endianness, validationOptions);
    this.InitArrayWindow_(data, 0, data.Length, 0);
  }

  public void Reset(
      ReadOnlyMemory<byte> data,
      Endianness? endianness = null,
      SchemaValidationOptions? validationOptions = null) {
    this.ResetCore_(endianness, validationOptions);
    if (MemoryMarshal.TryGetArray(data, out var segment) &&
        segment.Array != null) {
      this.InitArrayWindow_(segment.Array, segment.Offset, segment.Count, 0);
    } else {
      this.InitDirectMemory_(data);
    }
  }

  public void Reset(
      Stream baseStream,
      Endianness? endianness = null,
      bool leaveOpen = false,
      SchemaValidationOptions? validationOptions = null) {
    if (baseStream == null) {
      throw new ArgumentNullException(nameof(baseStream));
    }
    if (!baseStream.CanRead) {
      throw new ArgumentException("Stream must be readable.", nameof(baseStream));
    }

    this.ResetCore_(endianness, validationOptions, baseStream);
    this.leaveOpen_ = leaveOpen;
    this.InitFromRawStream_(baseStream);
  }

  public void Reset(
      ISeekableReadableStream baseStream,
      Endianness? endianness = null,
      SchemaValidationOptions? validationOptions = null) {
    if (baseStream == null) {
      throw new ArgumentNullException(nameof(baseStream));
    }

    this.ResetCore_(endianness, validationOptions, nextReadable: baseStream);
    this.InitFromReadableStream_(
        baseStream,
        (baseStream as ReadableStream)?.Impl);
  }

  private void ResetCore_(
      Endianness? endianness,
      SchemaValidationOptions? validationOptions,
      Stream? nextRawStream = null,
      ISeekableReadableStream? nextReadable = null) {
    while (this.transformReadStack_ is { Count: > 0 }) {
      this.EndTransformRead();
    }

    if (!this.disposed_) {
      var curAbs = this.AbsolutePositionInternal_;
      if (this.leaveOpen_ && this.isSeekable_) {
        if (this.rawStream_ != null &&
            !ReferenceEquals(this.rawStream_, nextRawStream)) {
          this.rawStream_.Position = curAbs;
        } else if (this.baseStream_ != null &&
                   !ReferenceEquals(this.baseStream_, nextReadable)) {
          this.baseStream_.Position = curAbs;
        }
      }

      if (!this.leaveOpen_ &&
          this.rawStream_ != null &&
          !ReferenceEquals(this.rawStream_, nextRawStream)) {
        this.rawStream_.Dispose();
      }
      if (this.baseStream_ != null &&
          !ReferenceEquals(this.baseStream_, nextReadable)) {
        this.baseStream_.Dispose();
      }
    }

    this.rawStream_ = null;
    this.baseStream_ = null;
    this.leaveOpen_ = false;
    this.directMemory_ = default;
    this.hasDirectMemory_ = false;
    this.disposed_ = false;
    this.positionStack_?.Clear();
    this.scopedReadStack_?.Clear();
    this.positionStackCount_ = 1;
    this.currentScopeMinPositionStackCount_ = 1;
    this.endiannessStack_?.Clear();
    this.currentEndiannessFrame_ = null;
    this.InitEndianness_(endianness);
    this.validationOptions_ = validationOptions ?? SchemaValidationOptions.Default;
    this.context_?.Reset();
    this.cachedDecoder_?.Reset();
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

    if (!baseStream.CanRead) {
      throw new ArgumentException("Stream must be readable.", nameof(baseStream));
    }

    this.validationOptions_ = validationOptions ?? throw new ArgumentNullException(nameof(validationOptions));
    this.InitEndianness_(endianness);
    this.leaveOpen_ = leaveOpen;
    this.InitFromRawStream_(baseStream);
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
      long initialAbsPos,
      bool preserveStreamState = false) {
    if (!preserveStreamState) {
      this.baseStream_ = null;
      this.rawStream_ = null;
      this.leaveOpen_ = false;
    }
    this.isSeekable_ = true;
    this.isArrayBacked_ = true;
    this.hasDirectMemory_ = false;
    this.directMemory_ = default;
    this.windowArray_ = array;
    this.windowStartIndex_ = startOffset;
    this.windowBaseAbsPos_ = -startOffset;
    this.windowPos_ = startOffset + checked((int) initialAbsPos);
    this.windowValidEnd_ = startOffset + count;
    this.totalLength_ = count;
    this.currentBaseOffset_ = 0;
    this.currentScopeOffset_ = 0;
    this.currentScopeEnd_ = count;
    this.windowAvailableEnd_ = startOffset + count;
  }

  private void InitFromRawStream_(Stream stream) {
    this.baseStream_ = null;
    this.rawStream_ = stream;
    this.isSeekable_ = stream.CanSeek;

    var initPos = this.isSeekable_ ? stream.Position : 0L;
    if (this.isSeekable_ &&
        stream is MemoryStream ms &&
        ms.TryGetBuffer(out var seg) &&
        seg.Array != null) {
      this.InitArrayWindow_(
          seg.Array,
          seg.Offset,
          seg.Count,
          initPos,
          preserveStreamState: true);
      return;
    }

    var len = this.isSeekable_ ? stream.Length : long.MaxValue;
    this.isArrayBacked_ = false;
    this.hasDirectMemory_ = false;
    this.directMemory_ = default;
    this.windowArray_ = Array.Empty<byte>();
    this.windowStartIndex_ = 0;
    this.windowBaseAbsPos_ = initPos;
    this.windowPos_ = 0;
    this.windowValidEnd_ = 0;
    this.windowAvailableEnd_ = 0;
    this.totalLength_ = len;
    this.currentBaseOffset_ = 0;
    this.currentScopeOffset_ = 0;
    this.currentScopeEnd_ = len;
  }

  private void InitFromReadableStream_(
      ISeekableReadableStream readable,
      Stream? rawStream) {
    this.baseStream_ = readable;
    this.rawStream_ = rawStream;
    this.isSeekable_ = rawStream?.CanSeek ?? true;
    if (this.isSeekable_ && readable is ReadableStream rs) {
      this.isSeekable_ = rs.CanSeek;
    }

    var initPos = this.isSeekable_ ? readable.Position : 0L;
    if (this.isSeekable_ &&
        rawStream is MemoryStream ms &&
        ms.TryGetBuffer(out var seg) &&
        seg.Array != null) {
      this.InitArrayWindow_(
          seg.Array,
          seg.Offset,
          seg.Count,
          initPos,
          preserveStreamState: true);
      return;
    }

    var len = this.isSeekable_ ? readable.Length : long.MaxValue;
    this.isArrayBacked_ = false;
    this.hasDirectMemory_ = false;
    this.directMemory_ = default;
    this.windowArray_ = Array.Empty<byte>();
    this.windowStartIndex_ = 0;
    this.windowBaseAbsPos_ = initPos;
    this.windowPos_ = 0;
    this.windowValidEnd_ = 0;
    this.windowAvailableEnd_ = 0;
    this.totalLength_ = len;
    this.currentBaseOffset_ = 0;
    this.currentScopeOffset_ = 0;
    this.currentScopeEnd_ = len;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void RecomputeWindowAvailableEnd_() {
    if (this.hasDirectMemory_) {
      this.windowAvailableEnd_ = this.windowStartIndex_;
      return;
    }

    var scopeRem =
        this.currentScopeEnd_ - (this.windowBaseAbsPos_ + this.windowStartIndex_);
    if (scopeRem <= 0) {
      this.windowAvailableEnd_ = this.windowStartIndex_;
    } else {
      var validLen = this.windowValidEnd_ - this.windowStartIndex_;
      this.windowAvailableEnd_ =
          this.windowStartIndex_ + (int) Math.Min(validLen, scopeRem);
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

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private int ReadOnceFromSource_(byte[] buf, int offset, int count) {
    if (this.rawStream_ != null) {
#if NET8_0_OR_GREATER
      return this.rawStream_.Read(buf.AsSpan(offset, count));
#else
      return this.rawStream_.Read(buf, offset, count);
#endif
    }

    return this.baseStream_!.TryToReadIntoBuffer(buf.AsSpan(offset, count));
  }

  private int ReadAtMostLoop_(byte[] buf, int offset, int count) {
    var total = 0;
    while (total < count) {
      var read = this.ReadOnceFromSource_(buf, offset + total, count - total);
      if (read <= 0) {
        break;
      }
      total += read;
    }
    return total;
  }

  private void ReadExactFromSource_(Span<byte> dst) {
    if (this.rawStream_ != null) {
#if NET7_0_OR_GREATER
      this.rawStream_.ReadExactly(dst);
#else
      var buf = this.readAheadBuf_ ??=
          ArrayPool<byte>.Shared.Rent(READ_AHEAD_BUFFER_SIZE_);
      var offset = 0;
      while (offset < dst.Length) {
        var toRead = Math.Min(buf.Length, dst.Length - offset);
        var read = this.rawStream_.Read(buf, 0, toRead);
        if (read <= 0) {
          throw new EndOfStreamException();
        }
        buf.AsSpan(0, read).CopyTo(dst.Slice(offset));
        offset += read;
      }
#endif
      return;
    }

    this.baseStream_!.ReadIntoBuffer(dst);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void RefillWindowAtCurrentPos_() {
    if (this.baseStream_ == null && this.rawStream_ == null) {
      return;
    }

    var curAbs = this.windowBaseAbsPos_ + this.windowPos_;
    if (this.isSeekable_ &&
        curAbs != this.windowBaseAbsPos_ + this.windowValidEnd_) {
      if (this.rawStream_ != null) {
        this.rawStream_.Position = curAbs;
      } else {
        this.baseStream_!.Position = curAbs;
      }
    }

    var buf = this.readAheadBuf_ ??=
        ArrayPool<byte>.Shared.Rent(READ_AHEAD_BUFFER_SIZE_);
    var toRead = this.totalLength_ == long.MaxValue
        ? buf.Length
        : (int) Math.Min(
            buf.Length,
            Math.Max(0L, this.totalLength_ - curAbs));

    this.windowArray_ = buf;
    this.windowStartIndex_ = 0;
    this.windowBaseAbsPos_ = curAbs;
    this.windowPos_ = 0;
    this.windowValidEnd_ = toRead > 0
        ? this.ReadOnceFromSource_(buf, 0, toRead)
        : 0;
    this.RecomputeWindowAvailableEnd_();
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  internal bool EnsureBufferedForPeek_(int neededBytes) {
    if (neededBytes <= 0) {
      return true;
    }

    var avail = this.windowAvailableEnd_ - this.windowPos_;
    if (avail >= neededBytes) {
      return true;
    }

    if ((this.baseStream_ == null && this.rawStream_ == null) ||
        this.isArrayBacked_ ||
        this.hasDirectMemory_) {
      return false;
    }

    var curAbs = this.AbsolutePositionInternal_;
    var oldBuf = this.readAheadBuf_;
    var minCap = Math.Max(READ_AHEAD_BUFFER_SIZE_, neededBytes);
    var buf = oldBuf != null && oldBuf.Length >= minCap
        ? oldBuf
        : ArrayPool<byte>.Shared.Rent(minCap);

    // Compact any unread buffered bytes to the front before topping up.
    var tailCount = Math.Max(0, this.windowValidEnd_ - this.windowPos_);
    if (tailCount > 0 && this.windowArray_.Length > 0) {
      Buffer.BlockCopy(
          this.windowArray_,
          this.windowPos_,
          buf,
          0,
          tailCount);
    }

    if (oldBuf != null && !ReferenceEquals(oldBuf, buf)) {
      ArrayPool<byte>.Shared.Return(oldBuf);
    }
    this.readAheadBuf_ = buf;

    this.windowArray_ = buf;
    this.windowStartIndex_ = 0;
    this.windowBaseAbsPos_ = curAbs;
    this.windowPos_ = 0;
    this.windowValidEnd_ = tailCount;

    var maxPossible = this.currentScopeEnd_ == long.MaxValue
        ? buf.Length
        : (int) Math.Min(buf.Length, Math.Max(0L, this.currentScopeEnd_ - curAbs));

    if (this.windowValidEnd_ < neededBytes &&
        this.windowValidEnd_ < maxPossible) {
      var read = this.ReadAtMostLoop_(
          buf,
          this.windowValidEnd_,
          maxPossible - this.windowValidEnd_);
      this.windowValidEnd_ += read;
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

    while (this.transformReadStack_ is { Count: > 0 }) {
      this.EndTransformRead();
    }

    var curAbs = this.AbsolutePositionInternal_;
    if (this.leaveOpen_ && this.isSeekable_) {
      if (this.rawStream_ != null) {
        this.rawStream_.Position = curAbs;
      } else if (this.baseStream_ != null) {
        this.baseStream_.Position = curAbs;
      }
    }

    if (this.readAheadBuf_ != null) {
      ArrayPool<byte>.Shared.Return(this.readAheadBuf_);
      this.readAheadBuf_ = null;
    }

    this.pooledTransformWriter_?.Dispose();
    this.pooledTransformWriter_ = null;

    this.windowArray_ = Array.Empty<byte>();
    this.windowStartIndex_ = 0;
    this.windowBaseAbsPos_ = 0;
    this.windowPos_ = 0;
    this.windowValidEnd_ = 0;
    this.windowAvailableEnd_ = 0;
    if (!this.leaveOpen_) {
      this.rawStream_?.Dispose();
    }
    this.rawStream_ = null;
    this.baseStream_?.Dispose();
    this.baseStream_ = null;
    this.disposed_ = true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void AssertCanReadElements_(long count, int bytesPerElement) {
    if (count < 0) {
      ThrowNegativeElementCount_();
    }

    if (count == 0 ||
        bytesPerElement <= 0 ||
        this.IsUnboundedNonSeekableScope_) {
      return;
    }

    var safeRemaining = Math.Max(
        0L,
        this.currentScopeEnd_ - this.AbsolutePositionInternal_);
    var maxElements = (bytesPerElement & (bytesPerElement - 1)) == 0
        ? bytesPerElement switch {
            1 => safeRemaining,
            2 => safeRemaining >> 1,
            4 => safeRemaining >> 2,
            8 => safeRemaining >> 3,
            16 => safeRemaining >> 4,
            _ => safeRemaining / bytesPerElement,
        }
        : safeRemaining / bytesPerElement;
    if (count > maxElements) {
      ThrowInsufficientElements_(this, count, bytesPerElement, safeRemaining);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowNegativeElementCount_()
    => throw new ArgumentOutOfRangeException(
        "count",
        "Element count cannot be negative.");

  internal static void AssertCanReadElements_(
      IBinaryReader br,
      long count,
      int bytesPerElement) {
    if (br is SchemaBinaryReader sbr) {
      sbr.AssertCanReadElements_(count, bytesPerElement);
      return;
    }

    if (count < 0) {
      ThrowNegativeElementCount_();
    }

    if (count == 0 || bytesPerElement <= 0) {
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
    if (this.windowAvailableEnd_ - pos >= dst.Length) {
      new ReadOnlySpan<byte>(this.windowArray_, pos, dst.Length).CopyTo(dst);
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
    if (avail > 0) {
      new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, avail)
          .CopyTo(dst);
      offset = avail;
      this.windowPos_ += avail;
    }

    var remaining = dst.Length - offset;
    if (remaining == 0) {
      return;
    }

    var curAbs = this.windowBaseAbsPos_ + this.windowPos_;
    if (this.isSeekable_ &&
        (this.windowArray_.Length == 0 ||
         curAbs != this.windowBaseAbsPos_ + this.windowValidEnd_)) {
      if (this.rawStream_ != null) {
        this.rawStream_.Position = curAbs;
      } else {
        this.baseStream_!.Position = curAbs;
      }
    }

    if (remaining >= READ_AHEAD_BUFFER_SIZE_) {
      this.ReadExactFromSource_(dst.Slice(offset));
      this.windowBaseAbsPos_ = curAbs + remaining;
      this.windowStartIndex_ = 0;
      this.windowPos_ = 0;
      this.windowValidEnd_ = 0;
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

      new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, chunkAvail)
          .CopyTo(dst.Slice(offset));
      this.windowPos_ += chunkAvail;
      offset += chunkAvail;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int TryToReadIntoBuffer(Span<byte> dst) {
    if (dst.Length == 0) {
      return 0;
    }

    if (this.IsUnboundedNonSeekableScope_) {
      this.EnsureBufferedForPeek_(dst.Length);
      var avail = this.windowAvailableEnd_ - this.windowPos_;
      if (avail <= 0) {
        return 0;
      }
      var toCopy = Math.Min(dst.Length, avail);
      new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, toCopy).CopyTo(dst);
      this.windowPos_ += toCopy;
      return toCopy;
    }

    var remaining = this.currentScopeEnd_ - this.AbsolutePositionInternal_;
    if (remaining <= 0) {
      return 0;
    }

    var maxReadCount = (int) Math.Min(dst.Length, remaining);
    this.ReadBytesCore_(dst.Slice(0, maxReadCount));
    return maxReadCount;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal bool TryGetActiveWindowSpan_(out ReadOnlySpan<byte> span) {
    if (this.hasDirectMemory_) {
      var scopeRem =
          this.currentScopeEnd_ - (this.windowBaseAbsPos_ + this.windowPos_);
      if (scopeRem <= 0) {
        span = default;
        return false;
      }

      var clamped = (int) Math.Min(scopeRem, int.MaxValue);
      span = this.directMemory_.Span.Slice(this.windowPos_, clamped);
      return true;
    }

    var avail = this.windowAvailableEnd_ - this.windowPos_;
    if (avail > 0) {
      span = new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, avail);
      return true;
    }

    span = default;
    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal bool TryReadDirectSpan_(int byteCount, out ReadOnlySpan<byte> span) {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var scopeRem =
          this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (byteCount >= 0 && byteCount <= scopeRem) {
        span = this.directMemory_.Span.Slice(pos, byteCount);
        this.windowPos_ = pos + byteCount;
        return true;
      }
    }

    span = default;
    return false;
  }

#if NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadFixedSpan(int byteCount, out ReadOnlySpan<byte> span) {
    var pos = this.windowPos_;
    var avail = this.windowAvailableEnd_ - pos;
    if (byteCount >= 0 && byteCount <= avail) {
      span = new ReadOnlySpan<byte>(this.windowArray_, pos, byteCount);
      this.windowPos_ = pos + byteCount;
      return true;
    }

    if (this.hasDirectMemory_) {
      var scopeRem =
          this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (byteCount >= 0 && byteCount <= scopeRem) {
        span = this.directMemory_.Span.Slice(pos, byteCount);
        this.windowPos_ = pos + byteCount;
        return true;
      }
    }

    span = default;
    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal bool TryGetRemainingContiguousSpan(out ReadOnlySpan<byte> remaining) {
    if (this.hasDirectMemory_) {
      var scopeRem = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + this.windowPos_);
      if (scopeRem <= 0) {
        remaining = ReadOnlySpan<byte>.Empty;
        return true;
      }

      var clamped = (int) Math.Min(scopeRem, int.MaxValue);
      remaining = this.directMemory_.Span.Slice(this.windowPos_, clamped);
      return true;
    }

    if (this.windowBaseAbsPos_ + this.windowAvailableEnd_ >= this.currentScopeEnd_) {
      var avail = this.windowAvailableEnd_ - this.windowPos_;
      remaining = avail > 0
          ? new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, avail)
          : ReadOnlySpan<byte>.Empty;
      return true;
    }

    remaining = default;
    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void AdvanceContiguousSpan(int consumed) => this.windowPos_ += consumed;

  bool ISchemaSpanReaderSource.CanUseSpanFastPath
    => !this.validationOptions_.ValidatePadding;

  bool ISchemaSpanReaderSource.TryGetRemainingContiguousSpan(
      out ReadOnlySpan<byte> remaining)
    => this.TryGetRemainingContiguousSpan(out remaining);

  void ISchemaSpanReaderSource.AdvanceContiguousSpan(int consumed)
    => this.AdvanceContiguousSpan(consumed);
#endif
}