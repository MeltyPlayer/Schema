using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

using CommunityToolkit.HighPerformance;

using schema.util.asserts;


namespace schema.text.reader;

internal sealed class BufferedTextSource : IDisposable {
  private static readonly UTF8Encoding UTF8_NO_BOM_ENCODING_ =
      new(encoderShouldEmitUTF8Identifier: false);
  private static readonly UTF32Encoding UTF32_BE_ENCODING_ =
      new(bigEndian: true, byteOrderMark: true);

  private const int CHAR_BUFFER_SIZE_ = 8192;
  private const int BYTE_BUFFER_SIZE_ = 8192;

  private string? directText_;
  private Stream? baseStream_;
  private long baseOffset_;
  private long totalByteLength_;
  private Decoder? decoder_;
  private int streamFixedBytesPerChar_;

  private byte[]? rawBuf_;
  private int rawStart_;
  private int rawEnd_;
  private long rawStreamRelPos_;

  private char[]? charBuf_;
  private int[]? chunkByteOffsets_;
  private int charPos_;
  private int charLen_;
  private long chunkByteStart_;
  private long chunkByteEnd_;
  private int chunkFixedStride_;
  private bool isDisposed_;

  public Encoding Encoding { get; private set; }

  public BufferedTextSource(string text) {
    this.Encoding = Encoding.Unicode;
    this.Reset(text);
  }

  public BufferedTextSource(Stream baseStream, Encoding? fallbackEncoding) {
    this.Encoding = UTF8_NO_BOM_ENCODING_;
    this.Reset(baseStream, fallbackEncoding);
  }

  public void Reset(string text) {
    if (text == null) {
      throw new ArgumentNullException(nameof(text));
    }

    this.baseStream_?.Dispose();
    this.baseStream_ = null;
    this.directText_ = text;
    this.Encoding = Encoding.Unicode;
    this.baseOffset_ = 0;
    this.totalByteLength_ = (long) text.Length * 2L;
    this.streamFixedBytesPerChar_ = 2;
    this.chunkFixedStride_ = 2;
    this.rawStart_ = 0;
    this.rawEnd_ = 0;
    this.rawStreamRelPos_ = 0;
    this.charPos_ = 0;
    this.charLen_ = text.Length;
    this.chunkByteStart_ = 0;
    this.chunkByteEnd_ = this.totalByteLength_;
    this.isDisposed_ = false;
  }

  public void Reset(Stream baseStream, Encoding? fallbackEncoding) {
    if (baseStream == null) {
      throw new ArgumentNullException(nameof(baseStream));
    }
    if (!baseStream.CanRead || !baseStream.CanSeek) {
      throw new ArgumentException(
          "Stream must be readable and seekable.",
          nameof(baseStream));
    }

    if (this.baseStream_ != null &&
        !ReferenceEquals(this.baseStream_, baseStream)) {
      this.baseStream_.Dispose();
    }

    this.directText_ = null;
    this.baseStream_ = baseStream;
    var detected = DetectEncoding_(baseStream, fallbackEncoding);
    if (!ReferenceEquals(this.Encoding, detected) || this.decoder_ == null) {
      this.Encoding = detected;
      this.decoder_ = detected.GetDecoder();
    } else {
      this.decoder_.Reset();
    }

    this.baseOffset_ = baseStream.Position;
    this.totalByteLength_ = baseStream.Length - this.baseOffset_;
    this.rawStart_ = 0;
    this.rawEnd_ = 0;
    this.rawStreamRelPos_ = 0;
    this.charPos_ = 0;
    this.charLen_ = 0;
    this.chunkByteStart_ = 0;
    this.chunkByteEnd_ = 0;
    this.chunkFixedStride_ = 0;
    this.isDisposed_ = false;

    if (this.Encoding.IsSingleByte) {
      this.streamFixedBytesPerChar_ = 1;
    } else if (this.Encoding.CodePage is 1200 or 1201) {
      this.streamFixedBytesPerChar_ = 2;
    } else {
      this.streamFixedBytesPerChar_ = 0;
    }
  }

  private static Encoding DetectEncoding_(
      Stream stream,
      Encoding? fallbackEncoding) {
    var originalPosition = stream.Position;
    Span<byte> bom = stackalloc byte[4];
    var bytesRead = 0;
    while (bytesRead < 4) {
      var n = stream.Read(bom.Slice(bytesRead));
      if (n == 0) {
        break;
      }
      bytesRead += n;
    }

    if (bytesRead >= 4) {
      if (bom[0] == 0x00 &&
          bom[1] == 0x00 &&
          bom[2] == 0xFE &&
          bom[3] == 0xFF) {
        stream.Position = originalPosition + 4;
        return UTF32_BE_ENCODING_;
      }

      if (bom[0] == 0xFF &&
          bom[1] == 0xFE &&
          bom[2] == 0x00 &&
          bom[3] == 0x00) {
        stream.Position = originalPosition + 4;
        return Encoding.UTF32;
      }
    }

    if (bytesRead >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF) {
      stream.Position = originalPosition + 3;
      return Encoding.UTF8;
    }

    if (bytesRead >= 2) {
      if (bom[0] == 0xFE && bom[1] == 0xFF) {
        stream.Position = originalPosition + 2;
        return Encoding.BigEndianUnicode;
      }

      if (bom[0] == 0xFF && bom[1] == 0xFE) {
        stream.Position = originalPosition + 2;
        return Encoding.Unicode;
      }
    }

    stream.Position = originalPosition;
    return fallbackEncoding ?? UTF8_NO_BOM_ENCODING_;
  }

  public void Dispose() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;
    if (this.rawBuf_ != null) {
      ArrayPool<byte>.Shared.Return(this.rawBuf_);
      this.rawBuf_ = null;
    }

    if (this.charBuf_ != null) {
      ArrayPool<char>.Shared.Return(this.charBuf_);
      this.charBuf_ = null;
    }

    if (this.chunkByteOffsets_ != null) {
      ArrayPool<int>.Shared.Return(this.chunkByteOffsets_);
      this.chunkByteOffsets_ = null;
    }

    this.baseStream_?.Dispose();
    this.baseStream_ = null;
    this.directText_ = null;
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.totalByteLength_;
  }

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get {
      if (this.directText_ != null) {
        return (long) this.charPos_ * 2L;
      }

      if (this.chunkFixedStride_ != 0) {
        return this.chunkByteStart_ +
               (long) this.charPos_ * this.chunkFixedStride_;
      }

      if (this.chunkByteOffsets_ == null) {
        return this.chunkByteStart_;
      }

      return this.chunkByteStart_ + this.chunkByteOffsets_[this.charPos_];
    }
  }

  public bool IsWindowAtEndOfStream {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.directText_ != null ||
           (this.rawStart_ >= this.rawEnd_ &&
            this.rawStreamRelPos_ >= this.totalByteLength_);
  }

  public bool Eof {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get {
      if (this.charPos_ < this.charLen_) {
        return false;
      }

      return !this.EnsureBufferedCharSlow_();
    }
  }

  public ReadOnlySpan<char> CurrentWindow {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get {
      if (this.directText_ != null) {
        return this.directText_.AsSpan(this.charPos_);
      }

      return this.charBuf_.AsSpan(this.charPos_, this.charLen_ - this.charPos_);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ReadOnlySpan<char> EnsureWindow() {
    if (this.directText_ != null) {
      return this.directText_.AsSpan(this.charPos_);
    }

    if (this.charPos_ < this.charLen_) {
      return this.charBuf_.AsSpan(this.charPos_, this.charLen_ - this.charPos_);
    }

    return this.EnsureContiguousWindowSlow_(1);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ReadOnlySpan<char> EnsureContiguousWindow(int minChars) {
    if (this.directText_ != null) {
      return this.directText_.AsSpan(this.charPos_);
    }

    var available = this.charLen_ - this.charPos_;
    if (available >= minChars) {
      return this.charBuf_.AsSpan(this.charPos_, available);
    }

    return this.EnsureContiguousWindowSlow_(minChars);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AdvanceChars(int count) => this.charPos_ += count;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char ReadChar() {
    Asserts.True(this.TryReadChar(out var c), "Attempted to read past EOF.");
    return c;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadChar(out char c) {
    if (this.charPos_ < this.charLen_) {
      c = this.directText_ != null
          ? this.directText_[this.charPos_++]
          : this.charBuf_![this.charPos_++];
      return true;
    }

    return this.TryReadCharSlow_(out c);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private bool TryReadCharSlow_(out char c) {
    if (!this.EnsureBufferedCharSlow_()) {
      c = default;
      return false;
    }

    c = this.directText_ != null
        ? this.directText_[this.charPos_++]
        : this.charBuf_![this.charPos_++];
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekChar(out char c) {
    if (this.charPos_ < this.charLen_) {
      c = this.directText_ != null
          ? this.directText_[this.charPos_]
          : this.charBuf_![this.charPos_];
      return true;
    }

    return this.TryPeekCharSlow_(out c);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private bool TryPeekCharSlow_(out char c) {
    if (!this.EnsureBufferedCharSlow_()) {
      c = default;
      return false;
    }

    c = this.directText_ != null
        ? this.directText_[this.charPos_]
        : this.charBuf_![this.charPos_];
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private int BytePosToChunkCharIndex_(long targetBytePos) {
    var rel = (int) (targetBytePos - this.chunkByteStart_);
    if (this.chunkFixedStride_ != 0) {
      var stride = this.chunkFixedStride_;
      var idx = stride == 2 ? (rel + 1) / 2 : rel;
      return Math.Min(idx, this.charLen_);
    }

    var offsets = this.chunkByteOffsets_!;
    if (rel == 0) {
      return 0;
    }

    if (rel >= offsets[this.charLen_]) {
      return this.charLen_;
    }

    var lo = 0;
    var hi = this.charLen_;
    while (lo < hi) {
      var mid = lo + ((hi - lo) >> 1);
      if (offsets[mid] < rel) {
        lo = mid + 1;
      } else {
        hi = mid;
      }
    }

    return lo;
  }

  public void ComputeLineAndColumn(
      long startBytePos,
      ref int lineNumber,
      ref int indexInLine,
      long targetBytePos,
      int tabWidth) {
    if (targetBytePos <= startBytePos) {
      return;
    }

    if (this.directText_ != null) {
      var startIdx = (int) Math.Min((startBytePos + 1) / 2, this.directText_.Length);
      var endIdx = (int) Math.Min((targetBytePos + 1) / 2, this.directText_.Length);
      if (endIdx > startIdx) {
        AccumulateLineIndicesForSpan_(
            this.directText_.AsSpan(startIdx, endIdx - startIdx),
            tabWidth,
            ref lineNumber,
            ref indexInLine);
      }
      return;
    }

    if (startBytePos >= this.chunkByteStart_ &&
        targetBytePos <= this.chunkByteEnd_ &&
        this.charLen_ > 0) {
      var startIdx = this.BytePosToChunkCharIndex_(startBytePos);
      var endIdx = this.BytePosToChunkCharIndex_(targetBytePos);
      if (endIdx > startIdx) {
        AccumulateLineIndicesForSpan_(
            this.charBuf_.AsSpan(startIdx, endIdx - startIdx),
            tabWidth,
            ref lineNumber,
            ref indexInLine);
      }
      return;
    }

    var savedPos = this.Position;
    this.SeekBytePosition(startBytePos);
    while (this.Position < targetBytePos) {
      var window = this.EnsureWindow();
      if (window.IsEmpty) {
        break;
      }

      if (this.chunkByteEnd_ <= targetBytePos) {
        AccumulateLineIndicesForSpan_(
            window,
            tabWidth,
            ref lineNumber,
            ref indexInLine);
        this.AdvanceChars(window.Length);
      } else {
        var endIdx = this.BytePosToChunkCharIndex_(targetBytePos);
        var count = endIdx - this.charPos_;
        if (count <= 0) {
          break;
        }
        AccumulateLineIndicesForSpan_(
            window.Slice(0, count),
            tabWidth,
            ref lineNumber,
            ref indexInLine);
        break;
      }
    }

    this.SeekBytePosition(savedPos);
  }

  private static void AccumulateLineIndicesForSpan_(
      ReadOnlySpan<char> span,
      int tabWidth,
      ref int lineNumber,
      ref int indexInLine) {
    if (span.IsEmpty) {
      return;
    }

#if NET8_0_OR_GREATER
    var firstCtrl = span.IndexOfAny(TextReaderConstants.CONTROL_SEARCH_VALUES);
    if (firstCtrl < 0) {
      indexInLine += span.Length;
      return;
    }

    var idx = 0;
    while (idx < span.Length) {
      var relCtrl = span.Slice(idx)
                        .IndexOfAny(TextReaderConstants.CONTROL_SEARCH_VALUES);
      if (relCtrl < 0) {
        indexInLine += span.Length - idx;
        return;
      }

      indexInLine += relCtrl;
      var c = span[idx + relCtrl];
      if (c == '\n') {
        indexInLine = 0;
        ++lineNumber;
      } else if (c == '\t') {
        var rem = indexInLine % tabWidth;
        indexInLine += tabWidth - rem;
      }
      idx += relCtrl + 1;
    }
#else
    for (var i = 0; i < span.Length; ++i) {
      var c = span[i];
      if (c == '\n') {
        indexInLine = 0;
        ++lineNumber;
      } else if (c == '\t') {
        var rem = indexInLine % tabWidth;
        indexInLine += tabWidth - rem;
      } else if (!char.IsControl(c)) {
        ++indexInLine;
      }
    }
#endif
  }

  public void SeekBytePosition(long targetBytePos) {
    if (targetBytePos < 0) {
      targetBytePos = 0;
    } else if (targetBytePos > this.totalByteLength_) {
      targetBytePos = this.totalByteLength_;
    }

    if (targetBytePos == this.Position) {
      return;
    }

    if (this.directText_ != null) {
      var charIdx = (int) Math.Min(
          (targetBytePos + 1) / 2,
          this.directText_.Length);
      this.charPos_ = charIdx;
      return;
    }

    if (targetBytePos >= this.chunkByteStart_ &&
        targetBytePos <= this.chunkByteEnd_ &&
        this.charLen_ > 0) {
      var rel = (int) (targetBytePos - this.chunkByteStart_);
      if (this.chunkFixedStride_ != 0) {
        var stride = this.chunkFixedStride_;
        var idx = stride == 2 ? (rel + 1) / 2 : rel;
        this.charPos_ = Math.Min(idx, this.charLen_);
        return;
      }

      var offsets = this.chunkByteOffsets_!;
      if (rel == 0) {
        this.charPos_ = 0;
        return;
      }

      if (rel >= offsets[this.charLen_]) {
        this.charPos_ = this.charLen_;
        return;
      }

      // Find first char index whose byte offset >= rel.
      var lo = 0;
      var hi = this.charLen_;
      while (lo < hi) {
        var mid = lo + ((hi - lo) >> 1);
        if (offsets[mid] < rel) {
          lo = mid + 1;
        } else {
          hi = mid;
        }
      }

      this.charPos_ = lo;
      return;
    }

    this.baseStream_!.Position = this.baseOffset_ + targetBytePos;
    this.rawStart_ = 0;
    this.rawEnd_ = 0;
    this.rawStreamRelPos_ = targetBytePos;
    this.decoder_!.Reset();
    this.charPos_ = 0;
    this.charLen_ = 0;
    this.chunkByteStart_ = targetBytePos;
    this.chunkByteEnd_ = targetBytePos;
    this.chunkFixedStride_ = 0;
  }

  private bool EnsureBufferedCharSlow_() {
    if (this.directText_ != null) {
      return this.charPos_ < this.charLen_;
    }

    if (this.charPos_ < this.charLen_) {
      return true;
    }

    return this.EnsureContiguousWindowSlow_(1).Length > 0;
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private ReadOnlySpan<char> EnsureContiguousWindowSlow_(int minChars) {
    if (this.directText_ != null) {
      return this.directText_.AsSpan(this.charPos_);
    }

    if (this.charLen_ - this.charPos_ >= minChars) {
      return this.charBuf_.AsSpan(this.charPos_, this.charLen_ - this.charPos_);
    }

    var neededCap = Math.Max(CHAR_BUFFER_SIZE_, minChars);
    if (this.charBuf_ == null || this.charBuf_.Length < neededCap) {
      var nextChars = ArrayPool<char>.Shared.Rent(neededCap);
      if (this.charBuf_ != null) {
        var remaining = this.charLen_ - this.charPos_;
        if (remaining > 0) {
          this.charBuf_.AsSpan(this.charPos_, remaining).CopyTo(nextChars);
        }
        ArrayPool<char>.Shared.Return(this.charBuf_);
      }
      this.charBuf_ = nextChars;

      if (this.chunkByteOffsets_ != null &&
          this.chunkByteOffsets_.Length < nextChars.Length + 1) {
        var nextOffsets = ArrayPool<int>.Shared.Rent(nextChars.Length + 1);
        var remaining = this.charLen_ - this.charPos_;
        if (remaining > 0) {
          this.chunkByteOffsets_
              .AsSpan(this.charPos_, remaining + 1)
              .CopyTo(nextOffsets);
        }
        ArrayPool<int>.Shared.Return(this.chunkByteOffsets_);
        this.chunkByteOffsets_ = nextOffsets;
      }
    }

    var unreadCount = this.charLen_ - this.charPos_;
    var curBytePos = this.Position;
    if (unreadCount > 0 && this.charPos_ > 0) {
      this.charBuf_.AsSpan(this.charPos_, unreadCount).CopyTo(this.charBuf_);
      if (this.chunkFixedStride_ == 0 && this.chunkByteOffsets_ != null) {
        var delta = this.chunkByteOffsets_[this.charPos_];
        for (var i = 0; i <= unreadCount; ++i) {
          this.chunkByteOffsets_[i] =
              this.chunkByteOffsets_[this.charPos_ + i] - delta;
        }
      }
    }

    this.chunkByteStart_ = curBytePos;
    this.charPos_ = 0;
    this.charLen_ = unreadCount;
    if (unreadCount == 0) {
      this.chunkByteEnd_ = curBytePos;
      this.chunkFixedStride_ = this.streamFixedBytesPerChar_;
    }

    while (this.charLen_ < minChars) {
      var filled = this.FillRawBytes_();
      if (!filled && this.rawStart_ >= this.rawEnd_) {
        break;
      }

      var decodedAny = this.DecodeAvailableRawIntoCharBuf_();
      if (!decodedAny && !filled) {
        break;
      }
    }

    return this.charBuf_.AsSpan(this.charPos_, this.charLen_ - this.charPos_);
  }

  private bool FillRawBytes_() {
    this.rawBuf_ ??= ArrayPool<byte>.Shared.Rent(BYTE_BUFFER_SIZE_);

    var unconsumed = this.rawEnd_ - this.rawStart_;
    if (unconsumed > 0 && this.rawStart_ > 0) {
      this.rawBuf_.AsSpan(this.rawStart_, unconsumed).CopyTo(this.rawBuf_);
    }

    this.rawStart_ = 0;
    this.rawEnd_ = unconsumed;

    var remainingInStream = this.totalByteLength_ - this.rawStreamRelPos_;
    if (remainingInStream <= 0) {
      return false;
    }

    var space = this.rawBuf_.Length - this.rawEnd_;
    if (space <= 0) {
      return false;
    }

    var toRead = (int) Math.Min(space, remainingInStream);
    var totalRead = 0;
    while (totalRead < toRead) {
      var read = this.baseStream_!.Read(
          this.rawBuf_,
          this.rawEnd_,
          toRead - totalRead);
      if (read <= 0) {
        break;
      }

      this.rawEnd_ += read;
      this.rawStreamRelPos_ += read;
      totalRead += read;
    }

    return totalRead > 0;
  }

  private bool DecodeAvailableRawIntoCharBuf_() {
    var rawAvail = this.rawEnd_ - this.rawStart_;
    if (rawAvail <= 0) {
      return false;
    }

    var charRoom = this.charBuf_!.Length - this.charLen_;
    if (charRoom <= 0) {
      return false;
    }

    var isStreamAtEnd = this.rawStreamRelPos_ >= this.totalByteLength_;

    if (this.streamFixedBytesPerChar_ == 1) {
      var count = Math.Min(rawAvail, charRoom);
      var bytes = this.rawBuf_.AsSpan(this.rawStart_, count);
      var chars = this.charBuf_.AsSpan(this.charLen_, count);
      var actualChars = this.Encoding.GetChars(bytes, chars);
      this.rawStart_ += count;
      if (this.chunkFixedStride_ == 1 && actualChars == count) {
        this.charLen_ += actualChars;
        this.chunkByteEnd_ += count;
      } else {
        this.MaterializeFixedOffsetsIfNeeded_();
        for (var i = 1; i <= actualChars; ++i) {
          this.chunkByteOffsets_![this.charLen_ + i] =
              this.chunkByteOffsets_[this.charLen_] + i;
        }
        this.charLen_ += actualChars;
        this.chunkByteOffsets_![this.charLen_] =
            (int) (this.chunkByteEnd_ - this.chunkByteStart_) + count;
        this.chunkByteEnd_ += count;
      }

      return actualChars > 0;
    }

    if (this.streamFixedBytesPerChar_ == 2) {
      var maxBytes = Math.Min(rawAvail, charRoom * 2);
      var evenBytes = maxBytes & ~1;
      if (evenBytes == 0 && !isStreamAtEnd) {
        return false;
      }

      var byteCount = evenBytes > 0 ? evenBytes : (isStreamAtEnd ? rawAvail : 0);
      var bytes = this.rawBuf_.AsSpan(this.rawStart_, byteCount);
      var chars = this.charBuf_.AsSpan(this.charLen_, charRoom);
      var actualChars = this.Encoding.GetChars(bytes, chars);
      this.rawStart_ += byteCount;
      if (this.chunkFixedStride_ == 2 && actualChars * 2 == byteCount) {
        this.charLen_ += actualChars;
        this.chunkByteEnd_ += byteCount;
      } else {
        this.MaterializeFixedOffsetsIfNeeded_();
        var baseOff = (int) (this.chunkByteEnd_ - this.chunkByteStart_);
        for (var i = 1; i < actualChars; ++i) {
          this.chunkByteOffsets_![this.charLen_ + i] = baseOff + i * 2;
        }
        this.charLen_ += actualChars;
        this.chunkByteOffsets_![this.charLen_] = baseOff + byteCount;
        this.chunkByteEnd_ += byteCount;
      }

      return actualChars > 0;
    }

    if (this.Encoding.CodePage == 65001) {
      return this.DecodeUtf8IntoCharBuf_(isStreamAtEnd);
    }

    return this.DecodeVariableEncodingIntoCharBuf_(isStreamAtEnd);
  }

  private unsafe bool DecodeUtf8IntoCharBuf_(bool isStreamAtEnd) {
    var startCharLen = this.charLen_;
    var startRawPos = this.rawStart_;
    var rawSpan = this.rawBuf_.AsSpan(this.rawStart_, this.rawEnd_ - this.rawStart_);
    var charBuf = this.charBuf_!;

    // Fast pure-ASCII widening pass
    var maxAscii = Math.Min(rawSpan.Length, charBuf.Length - this.charLen_);
#if NET8_0_OR_GREATER
    Ascii.ToUtf16(
        rawSpan.Slice(0, maxAscii),
        charBuf.AsSpan(this.charLen_, maxAscii),
        out var asciiRun);
#else
    var asciiRun = 0;
    while (asciiRun < maxAscii && rawSpan[asciiRun] < 0x80) {
      charBuf[this.charLen_ + asciiRun] = (char) rawSpan[asciiRun];
      asciiRun++;
    }
#endif

    if (asciiRun > 0) {
      if (this.charLen_ == 0 && asciiRun == rawSpan.Length) {
        this.chunkFixedStride_ = 1;
        this.charLen_ = asciiRun;
        this.rawStart_ += asciiRun;
        this.chunkByteEnd_ += asciiRun;
        return true;
      }

      if (this.chunkFixedStride_ == 0) {
        this.EnsureOffsetsBuffer_();
        var baseOff = (int) (this.chunkByteEnd_ - this.chunkByteStart_);
        for (var i = 1; i <= asciiRun; ++i) {
          this.chunkByteOffsets_![this.charLen_ + i] = baseOff + i;
        }
      } else if (this.chunkFixedStride_ == 1) {
        // Still fixed 1 byte per char so far.
      }

      this.charLen_ += asciiRun;
      this.rawStart_ += asciiRun;
      this.chunkByteEnd_ += asciiRun;
      if (asciiRun == rawSpan.Length || this.charLen_ >= charBuf.Length) {
        return true;
      }
    }

    // Handle remaining bytes containing non-ASCII sequences
    this.MaterializeFixedOffsetsIfNeeded_();
    var offsets = this.chunkByteOffsets_!;
    var baseByteOffset = (int) (this.chunkByteEnd_ - this.chunkByteStart_);
    var scalar = stackalloc char[2];
    var decoder = this.decoder_!;
    decoder.Reset();

    while (this.rawStart_ < this.rawEnd_ && this.charLen_ < charBuf.Length) {
      var nextByte = this.rawBuf_![this.rawStart_];
      if (nextByte < 0x80) {
        charBuf[this.charLen_] = (char) nextByte;
        this.charLen_++;
        baseByteOffset++;
        offsets[this.charLen_] = baseByteOffset;
        this.rawStart_++;
        this.chunkByteEnd_++;
        continue;
      }

      // Check expected UTF-8 sequence length so we don't split across raw buffer end
      var seqLen = nextByte switch {
          >= 0xF0 => 4,
          >= 0xE0 => 3,
          >= 0xC2 => 2,
          _ => 1,
      };
      var rawAvail = this.rawEnd_ - this.rawStart_;
      if (rawAvail < seqLen && !isStreamAtEnd) {
        break;
      }

      var prevRaw = this.rawStart_;
      var sliceLen = Math.Min(seqLen, rawAvail);
      var consumedForScalar = 0;
      var charsEmitted = 0;
      fixed (byte* rawPtr = this.rawBuf_) {
        if (sliceLen == seqLen && seqLen >= 2) {
          decoder.Convert(
              rawPtr + this.rawStart_,
              sliceLen,
              scalar,
              2,
              false,
              out consumedForScalar,
              out charsEmitted,
              out _);
        }

        if (charsEmitted == 0 ||
            charsEmitted > 2 ||
            (charsEmitted == 2 && !char.IsHighSurrogate(scalar[0]))) {
          if (consumedForScalar > 0) {
            decoder.Reset();
            consumedForScalar = 0;
            charsEmitted = 0;
          }

          while (this.rawStart_ + consumedForScalar < this.rawEnd_) {
            var singleFlush = isStreamAtEnd &&
                              (this.rawStart_ + consumedForScalar == this.rawEnd_ - 1);
            decoder.Convert(
                rawPtr + this.rawStart_ + consumedForScalar,
                1,
                scalar,
                2,
                singleFlush,
                out var bUsed,
                out var cUsed,
                out _);
            consumedForScalar += bUsed;
            if (cUsed > 0) {
              charsEmitted = cUsed;
              break;
            }
            if (bUsed == 0) {
              break;
            }
          }
        }
      }

      if (charsEmitted == 0) {
        if (!isStreamAtEnd) {
          decoder.Reset();
          this.rawStart_ = prevRaw;
          break;
        }
        this.rawStart_ += consumedForScalar;
        this.chunkByteEnd_ += consumedForScalar;
        baseByteOffset += consumedForScalar;
        continue;
      }

      if (this.charLen_ + charsEmitted > charBuf.Length) {
        decoder.Reset();
        this.rawStart_ = prevRaw;
        break;
      }

      this.rawStart_ += consumedForScalar;
      this.chunkByteEnd_ += consumedForScalar;
      baseByteOffset += consumedForScalar;
      for (var c = 0; c < charsEmitted; ++c) {
        charBuf[this.charLen_++] = scalar[c];
        offsets[this.charLen_] = baseByteOffset;
      }
    }

    return this.charLen_ > startCharLen || this.rawStart_ > startRawPos;
  }

  private unsafe bool DecodeVariableEncodingIntoCharBuf_(bool isStreamAtEnd) {
    this.MaterializeFixedOffsetsIfNeeded_();
    var startCharLen = this.charLen_;
    var charBuf = this.charBuf_!;
    var offsets = this.chunkByteOffsets_!;
    var baseByteOffset = (int) (this.chunkByteEnd_ - this.chunkByteStart_);
    var scalar = stackalloc char[2];
    var decoder = this.decoder_!;
    decoder.Reset();

    while (this.rawStart_ < this.rawEnd_ && this.charLen_ < charBuf.Length) {
      var prevRaw = this.rawStart_;
      var consumedForScalar = 0;
      var charsEmitted = 0;
      fixed (byte* rawPtr = this.rawBuf_) {
        while (this.rawStart_ + consumedForScalar < this.rawEnd_) {
          var singleFlush = isStreamAtEnd &&
                            (this.rawStart_ + consumedForScalar == this.rawEnd_ - 1);
          decoder.Convert(
              rawPtr + this.rawStart_ + consumedForScalar,
              1,
              scalar,
              2,
              singleFlush,
              out var bUsed,
              out var cUsed,
              out _);
          consumedForScalar += bUsed;
          if (cUsed > 0) {
            charsEmitted = cUsed;
            break;
          }

          if (bUsed == 0) {
            break;
          }
        }
      }

      if (charsEmitted == 0) {
        if (!isStreamAtEnd) {
          decoder.Reset();
          this.rawStart_ = prevRaw;
          break;
        }
        this.rawStart_ += consumedForScalar;
        this.chunkByteEnd_ += consumedForScalar;
        baseByteOffset += consumedForScalar;
        continue;
      }

      if (this.charLen_ + charsEmitted > charBuf.Length) {
        decoder.Reset();
        this.rawStart_ = prevRaw;
        break;
      }

      this.rawStart_ += consumedForScalar;
      this.chunkByteEnd_ += consumedForScalar;
      baseByteOffset += consumedForScalar;
      for (var c = 0; c < charsEmitted; ++c) {
        charBuf[this.charLen_++] = scalar[c];
        offsets[this.charLen_] = baseByteOffset;
      }
    }

    return this.charLen_ > startCharLen;
  }

  private void EnsureOffsetsBuffer_() {
    if (this.chunkByteOffsets_ != null &&
        this.chunkByteOffsets_.Length >= this.charBuf_!.Length + 1) {
      return;
    }

    var needed = (this.charBuf_?.Length ?? CHAR_BUFFER_SIZE_) + 1;
    var next = ArrayPool<int>.Shared.Rent(needed);
    if (this.chunkByteOffsets_ != null) {
      ArrayPool<int>.Shared.Return(this.chunkByteOffsets_);
    }
    this.chunkByteOffsets_ = next;
    this.chunkByteOffsets_[0] = 0;
  }

  private void MaterializeFixedOffsetsIfNeeded_() {
    if (this.chunkFixedStride_ == 0) {
      this.EnsureOffsetsBuffer_();
      return;
    }

    var stride = this.chunkFixedStride_;
    this.chunkFixedStride_ = 0;
    this.EnsureOffsetsBuffer_();
    var offsets = this.chunkByteOffsets_!;
    for (var i = 0; i <= this.charLen_; ++i) {
      offsets[i] = i * stride;
    }
  }
}

