using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using schema.binary.attributes;
using schema.text.reader;
using schema.util.asserts;
using schema.util.strings;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  private const int MAX_STACKALLOC_COUNT_ = 256;

  // ASCII Chars
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertChar(char expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadChar());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char ReadChar() {
    var b = this.ReadByte();
    return b <= 0x7F ? (char) b : '?';
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char[] ReadChars(long count) {
    this.AssertCanReadElements_(count, 1);
    var newArray = AllocateUninitializedArray_<char>(checked((int) count));
    this.ReadChars(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadChars(Span<char> dst) {
    if (dst.Length == 0) {
      return;
    }

    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= dst.Length) {
      var src = new ReadOnlySpan<byte>(this.windowArray_, pos, dst.Length);
      this.windowPos_ = pos + dst.Length;
#if NET8_0_OR_GREATER
      Encoding.ASCII.GetChars(src, dst);
#else
      for (var i = 0; i < src.Length; ++i) {
        var b = src[i];
        dst[i] = b <= 0x7F ? (char) b : '?';
      }
#endif
      return;
    }

    this.ReadCharsSlow_(dst);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void ReadCharsSlow_(Span<char> dst) {
    byte[]? rentedBytes = null;
    Span<byte> bytes = dst.Length <= MAX_STACKALLOC_COUNT_
        ? stackalloc byte[dst.Length]
        : (rentedBytes = ArrayPool<byte>.Shared.Rent(dst.Length)).AsSpan(
            0,
            dst.Length);

    try {
      this.ReadBytesSlow_(bytes);
#if NET8_0_OR_GREATER
      Encoding.ASCII.GetChars(bytes, dst);
#else
      for (var i = 0; i < dst.Length; ++i) {
        var b = bytes[i];
        dst[i] = b <= 0x7F ? (char) b : '?';
      }
#endif
    } finally {
      if (rentedBytes != null) {
        ArrayPool<byte>.Shared.Return(rentedBytes);
      }
    }
  }


  // Enum encoded Chars
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertChar(TextEncoding encodingType, char expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadChar(encodingType));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char ReadChar(TextEncoding encodingType)
    => this.ReadChar(encodingType.GetEncoding(this.Endianness));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char[] ReadChars(TextEncoding encodingType, long count)
    => this.ReadChars(encodingType.GetEncoding(this.Endianness), count);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadChars(TextEncoding encodingType, Span<char> dst)
    => this.ReadChars(encodingType.GetEncoding(this.Endianness), dst);


  // Encoded Chars
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertChar(Encoding encoding, char expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadChar(encoding));

  public unsafe char ReadChar(Encoding encoding) {
    char c;
    var ptr = &c;
    this.ReadChars(encoding, new Span<char>(ptr, 1));
    return c;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char[] ReadChars(Encoding encoding, long count) {
    this.AssertCanReadElements_(count, 1);
    var newArray = AllocateUninitializedArray_<char>(checked((int) count));
    this.ReadChars(encoding, newArray);
    return newArray;
  }

  public unsafe void ReadChars(Encoding encoding, Span<char> dst) {
    if (dst.Length == 0) {
      return;
    }

    if (encoding.IsSingleByte) {
      this.AssertCanReadElements_(dst.Length, 1);
      var pos = this.windowPos_;
      if (this.windowAvailableEnd_ - pos >= dst.Length) {
        var src = new ReadOnlySpan<byte>(this.windowArray_, pos, dst.Length);
        this.windowPos_ = pos + dst.Length;
        encoding.GetChars(src, dst);
        return;
      }

      byte[]? singleRented = null;
      Span<byte> singleBytes = dst.Length <= MAX_STACKALLOC_COUNT_
          ? stackalloc byte[dst.Length]
          : (singleRented = ArrayPool<byte>.Shared.Rent(dst.Length)).AsSpan(
              0,
              dst.Length);
      try {
        this.ReadBytes(singleBytes);
        encoding.GetChars(singleBytes, dst);
      } finally {
        if (singleRented != null) {
          ArrayPool<byte>.Shared.Return(singleRented);
        }
      }
      return;
    }

    if (IsUtf16Encoding_(encoding)) {
      var byteCount = dst.Length * 2;
      this.AssertCanReadElements_(byteCount, 1);
      var pos = this.windowPos_;
      if (this.windowAvailableEnd_ - pos >= byteCount) {
        var src = new ReadOnlySpan<byte>(this.windowArray_, pos, byteCount);
        this.windowPos_ = pos + byteCount;
        encoding.GetChars(src, dst);
        return;
      }

      byte[]? utf16Rented = null;
      Span<byte> utf16Bytes = byteCount <= MAX_STACKALLOC_COUNT_
          ? stackalloc byte[byteCount]
          : (utf16Rented = ArrayPool<byte>.Shared.Rent(byteCount)).AsSpan(
              0,
              byteCount);
      try {
        this.ReadBytes(utf16Bytes);
        encoding.GetChars(utf16Bytes, dst);
      } finally {
        if (utf16Rented != null) {
          ArrayPool<byte>.Shared.Return(utf16Rented);
        }
      }
      return;
    }

    var maxByteCount = encoding.GetMaxByteCount(dst.Length);
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(maxByteCount);
    }
    var basePosition = this.Position;
    var remaining = this.RemainingInCurrentScopeOrMax_;

    byte[]? rented = null;
    Span<byte> buffer = maxByteCount <= MAX_STACKALLOC_COUNT_
        ? stackalloc byte[maxByteCount]
        : (rented = ArrayPool<byte>.Shared.Rent(maxByteCount)).AsSpan(
            0,
            maxByteCount);

    try {
      var bytesRead = this.TryToReadIntoBuffer(buffer);
      if (bytesRead == 0) {
        this.Position = basePosition;
        Asserts.Equal(dst.Length, 0);
        return;
      }

      var atStreamEnd = bytesRead == remaining || bytesRead < buffer.Length;
      var nonFlushLen = IsUtf32Encoding_(encoding) ? (bytesRead & ~3) : bytesRead;
      var decoder = this.GetCachedDecoder_(encoding);
      fixed (byte* bufferPtr = buffer)
      fixed (char* dstPtr = dst) {
        var bytesUsed = 0;
        var charsUsed = 0;
        if (nonFlushLen > 0) {
          decoder.Convert(bufferPtr,
                          nonFlushLen,
                          dstPtr,
                          dst.Length,
                          false,
                          out bytesUsed,
                          out charsUsed,
                          out _);
        }

        if (charsUsed < dst.Length && atStreamEnd) {
          decoder.Convert(bufferPtr + bytesUsed,
                          bytesRead - bytesUsed,
                          dstPtr + charsUsed,
                          dst.Length - charsUsed,
                          true,
                          out var flushBytes,
                          out var flushChars,
                          out _);
          bytesUsed += flushBytes;
          charsUsed += flushChars;
        }

        if (charsUsed != dst.Length) {
          this.Position = basePosition;
          Asserts.Equal(dst.Length, charsUsed);
        }

        this.Position = basePosition + bytesUsed;
      }
    } catch {
      this.Position = basePosition;
      throw;
    } finally {
      if (rented != null) {
        ArrayPool<byte>.Shared.Return(rented);
      }
    }
  }


  private unsafe int ReadNextScalarChars_(Encoding encoding, Span<char> dst) {
    if (encoding.IsSingleByte) {
      Span<byte> single = stackalloc byte[1];
      if (this.TryReadBytes(single)) {
        return encoding.GetChars(single, dst);
      }
      return 0;
    }

    if (encoding.CodePage == 65001 && this.TryPeekByte(out var lead) && lead < 0x80) {
      this.ReadByte();
      dst[0] = (char) lead;
      return 1;
    }

    var maxByteCount = encoding.GetMaxByteCount(dst.Length);
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(Math.Min(maxByteCount, READ_AHEAD_BUFFER_SIZE_));
    }
    var basePosition = this.Position;
    var remaining = this.RemainingInCurrentScopeOrMax_;

    byte[]? rented = null;
    Span<byte> buffer = maxByteCount <= MAX_STACKALLOC_COUNT_
        ? stackalloc byte[maxByteCount]
        : (rented = ArrayPool<byte>.Shared.Rent(maxByteCount)).AsSpan(
            0,
            maxByteCount);

    try {
      var bytesRead = this.TryToReadIntoBuffer(buffer);
      if (bytesRead == 0) {
        this.Position = basePosition;
        return 0;
      }

      var isAtStreamEnd = bytesRead == remaining || bytesRead < buffer.Length;
      var decoder = this.GetCachedDecoder_(encoding);
      fixed (byte* bufferPtr = buffer)
      fixed (char* dstPtr = dst) {
        for (var i = 0; i < bytesRead; ++i) {
          var isLastAvailableByte = isAtStreamEnd && i == bytesRead - 1;
          decoder.Convert(
              bufferPtr + i,
              1,
              dstPtr,
              dst.Length,
              isLastAvailableByte,
              out _,
              out var charsUsed,
              out _);
          if (charsUsed > 0) {
            this.Position = basePosition + i + 1;
            return charsUsed;
          }
        }
      }

      this.Position = basePosition + bytesRead;
      return 0;
    } finally {
      if (rented != null) {
        ArrayPool<byte>.Shared.Return(rented);
      }
    }
  }


  // Read Up To
  public string ReadUpTo(char endToken) {
    if (endToken <= 0x7F && endToken != '?') {
      var avail = this.windowAvailableEnd_ - this.windowPos_;
      if (avail > 0) {
        var span = new ReadOnlySpan<byte>(
            this.windowArray_,
            this.windowPos_,
            avail);
        var idx = span.IndexOf((byte) endToken);
        if (idx >= 0) {
          this.windowPos_ += idx + 1;
          return idx == 0 ? string.Empty : DecodeAsciiSlice_(span.Slice(0, idx));
        }
        if (this.AbsolutePositionInternal_ + avail >= this.currentScopeEnd_) {
          this.windowPos_ += avail;
          return DecodeAsciiSlice_(span);
        }
      }

      if (!this.hasDirectMemory_) {
        return this.ReadUpToAsciiMultiChunk_((byte) endToken);
      }
    }

    return this.ReadUpToSlow_(endToken);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private string ReadUpToAsciiMultiChunk_(byte endTokenByte) {
    if (this.windowArray_.Length == 0) {
      this.RefillWindowAtCurrentPos_();
    }

    var rented = ArrayPool<byte>.Shared.Rent(256);
    var len = 0;
    try {
      while (!this.Eof) {
        var avail = this.windowAvailableEnd_ - this.windowPos_;
        if (avail <= 0) {
          this.RefillWindowAtCurrentPos_();
          avail = this.windowAvailableEnd_ - this.windowPos_;
          if (avail <= 0) {
            break;
          }
        }

        var span = new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, avail);
        var idx = span.IndexOf(endTokenByte);
        var copyLen = idx >= 0 ? idx : avail;
        if (len + copyLen > rented.Length) {
          GrowBytePool_(ref rented, len, len + copyLen);
        }
        span.Slice(0, copyLen).CopyTo(rented.AsSpan(len));
        len += copyLen;
        this.windowPos_ += idx >= 0 ? idx + 1 : avail;
        if (idx >= 0) {
          break;
        }
      }

      return len == 0 ? string.Empty : DecodeAsciiSlice_(rented.AsSpan(0, len));
    } finally {
      ArrayPool<byte>.Shared.Return(rented);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private string ReadUpToSlow_(char endToken) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);
    char c;
    if (this.IsUnboundedNonSeekableScope_) {
      while (!this.Eof && (c = this.ReadChar()) != endToken) {
        sb.Append(c);
      }
    } else {
      var remainingCharacters = this.Length - this.Position;
      while ((remainingCharacters--) > 0 && (c = this.ReadChar()) != endToken) {
        sb.Append(c);
      }
    }

    return sb.ToString();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static string DecodeAsciiSlice_(ReadOnlySpan<byte> bytes) {
    if (bytes.IsEmpty) {
      return string.Empty;
    }

    return Encoding.ASCII.GetString(bytes);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadUpTo(TextEncoding encodingType, char endToken)
    => this.ReadUpTo(encodingType.GetEncoding(this.Endianness), endToken);

  public string ReadUpTo(Encoding encoding, char endToken) {
    if (endToken == '\0') {
      if (IsByteZeroTerminatedEncoding_(encoding)) {
        return this.ReadByteZeroTerminatedString_(encoding);
      }

      if (IsUtf16Encoding_(encoding)) {
        return this.ReadUtf16ZeroTerminatedString_(encoding);
      }

      if (IsUtf32Encoding_(encoding)) {
        return this.ReadUtf32ZeroTerminatedString_(encoding);
      }
    }

    using var sb = new ValueStringBuilder(stackalloc char[256]);
    Span<char> scalar = stackalloc char[2];
    int count;
    while (!this.Eof && (count = this.ReadNextScalarChars_(encoding, scalar)) > 0) {
      for (var i = 0; i < count; ++i) {
        if (scalar[i] == endToken) {
          return sb.ToString();
        }

        sb.Append(scalar[i]);
      }
    }

    return sb.ToString();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static bool IsByteZeroTerminatedEncoding_(Encoding encoding)
    => encoding.CodePage is 20127 or 65001 or 28591 or 1252 or 932;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static bool IsUtf16Encoding_(Encoding encoding)
    => encoding.CodePage is 1200 or 1201;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static bool IsUtf32Encoding_(Encoding encoding)
    => encoding.CodePage is 12000 or 12001;

  private void AppendUpToScalar_(
      Encoding encoding,
      char endToken,
      ref ValueStringBuilder sb) {
    Span<char> scalar = stackalloc char[2];
    int count;
    while (!this.Eof && (count = this.ReadNextScalarChars_(encoding, scalar)) > 0) {
      for (var i = 0; i < count; ++i) {
        if (scalar[i] == endToken) {
          return;
        }
        sb.Append(scalar[i]);
      }
    }
  }

  private string ReadByteZeroTerminatedString_(Encoding encoding) {
    if (this.TryGetActiveWindowSpan_(out var span)) {
      var zeroIdx = span.IndexOf((byte) 0);
      if (zeroIdx >= 0) {
        this.windowPos_ += zeroIdx + 1;
        return zeroIdx == 0
            ? string.Empty
            : encoding.GetString(span.Slice(0, zeroIdx));
      }

      if (this.hasDirectMemory_ ||
          this.AbsolutePositionInternal_ + span.Length >= this.currentScopeEnd_) {
        this.windowPos_ += span.Length;
        return encoding.GetString(span);
      }
    } else if (this.Eof) {
      return string.Empty;
    }

    var rented = this.GatherByteZeroTerminatedSlow_(out var len);
    try {
      return len == 0 ? string.Empty : encoding.GetString(rented.AsSpan(0, len));
    } finally {
      ArrayPool<byte>.Shared.Return(rented);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private byte[] GatherByteZeroTerminatedSlow_(out int len) {
    // Multi-chunk or non-array fallback: gather raw bytes up to 0x00 or EOF.
    if (this.windowArray_.Length == 0 && !this.hasDirectMemory_) {
      this.RefillWindowAtCurrentPos_();
    }

    var rented = ArrayPool<byte>.Shared.Rent(256);
    len = 0;
    while (!this.Eof) {
      if (!this.hasDirectMemory_) {
        var avail = this.windowAvailableEnd_ - this.windowPos_;
        if (avail <= 0) {
          this.RefillWindowAtCurrentPos_();
          avail = this.windowAvailableEnd_ - this.windowPos_;
          if (avail <= 0) {
            break;
          }
        }

        var chunkSpan = new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, avail);
        var zeroIdx = chunkSpan.IndexOf((byte) 0);
        var copyLen = zeroIdx >= 0 ? zeroIdx : avail;
        if (len + copyLen > rented.Length) {
          GrowBytePool_(ref rented, len, len + copyLen);
        }
        chunkSpan.Slice(0, copyLen).CopyTo(rented.AsSpan(len));
        len += copyLen;
        this.windowPos_ += zeroIdx >= 0 ? zeroIdx + 1 : avail;
        if (zeroIdx >= 0) {
          break;
        }
      } else {
        var b = this.ReadByte();
        if (b == 0) {
          break;
        }
        if (len >= rented.Length) {
          GrowBytePool_(ref rented, len, len + 1);
        }
        rented[len++] = b;
      }
    }
    return rented;
  }

  private static void GrowBytePool_(ref byte[] rented, int validLen, int minCap) {
    var next = ArrayPool<byte>.Shared.Rent(Math.Max(rented.Length * 2, minCap));
    rented.AsSpan(0, validLen).CopyTo(next);
    ArrayPool<byte>.Shared.Return(rented);
    rented = next;
  }

  private string ReadUtf16ZeroTerminatedString_(Encoding encoding) {
    if (this.TryGetActiveWindowSpan_(out var rawSpan)) {
      var evenBytes = rawSpan.Length & ~1;
      if (evenBytes >= 2) {
        var byteSpan = rawSpan.Slice(0, evenBytes);
        var ushortIdx = MemoryMarshal.Cast<byte, ushort>(byteSpan).IndexOf((ushort) 0);
        if (ushortIdx >= 0) {
          var strByteLen = ushortIdx * 2;
          this.windowPos_ += strByteLen + 2;
          return strByteLen == 0
              ? string.Empty
              : encoding.GetString(byteSpan.Slice(0, strByteLen));
        }
      }

      if (this.hasDirectMemory_ ||
          (this.isArrayBacked_ &&
           this.AbsolutePositionInternal_ + rawSpan.Length >= this.currentScopeEnd_)) {
        this.windowPos_ += rawSpan.Length;
        return rawSpan.Length < 2
            ? string.Empty
            : encoding.GetString(rawSpan.Slice(0, evenBytes));
      }
    }

    return this.ReadZeroTerminatedSlow_(encoding);
  }

  private string ReadZeroTerminatedSlow_(Encoding encoding) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.AppendUpToScalar_(encoding, '\0', ref sb);
      return sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  private string ReadUtf32ZeroTerminatedString_(Encoding encoding) {
    var avail = this.windowAvailableEnd_ - this.windowPos_;
    if (avail > 0) {
      var quadBytes = avail & ~3;
      if (quadBytes >= 4) {
        var byteSpan = new ReadOnlySpan<byte>(
            this.windowArray_,
            this.windowPos_,
            quadBytes);
        var uintIdx = MemoryMarshal.Cast<byte, uint>(byteSpan).IndexOf(0u);
        if (uintIdx >= 0) {
          var strByteLen = uintIdx * 4;
          this.windowPos_ += strByteLen + 4;
          return strByteLen == 0
              ? string.Empty
              : encoding.GetString(byteSpan.Slice(0, strByteLen));
        }
      }

      if (this.isArrayBacked_ &&
          this.AbsolutePositionInternal_ + avail >= this.currentScopeEnd_) {
        var byteSpan = new ReadOnlySpan<byte>(
            this.windowArray_,
            this.windowPos_,
            avail);
        this.windowPos_ += avail;
        return avail < 4 ? string.Empty : encoding.GetString(byteSpan.Slice(0, quadBytes));
      }
    }

    return this.ReadZeroTerminatedSlow_(encoding);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadUpTo(TextEncoding encodingType,
                         ReadOnlySpan<char> endTokens)
    => this.ReadUpTo(encodingType.GetEncoding(this.Endianness), endTokens);

  public string ReadUpTo(Encoding encoding, ReadOnlySpan<char> endTokens) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);
    Span<char> scalar = stackalloc char[2];
    int count;
    while (!this.Eof && (count = this.ReadNextScalarChars_(encoding, scalar)) > 0) {
      for (var i = 0; i < count; ++i) {
        if (endTokens.IndexOf(scalar[i]) != -1) {
          return sb.ToString();
        }

        sb.Append(scalar[i]);
      }
    }

    return sb.ToString();
  }

  public string ReadUpTo(ReadOnlySpan<char> endTokens) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);
    while (!this.Eof) {
      var c = this.ReadChar();
      if (endTokens.IndexOf(c) != -1) {
        break;
      }

      sb.Append(c);
    }

    return sb.ToString();
  }

  public string ReadUpTo(ReadOnlySpan<string> endTokens) {
    var maxTokenLen = 0;
    foreach (var t in endTokens) {
      if (t.Length > maxTokenLen) {
        maxTokenLen = t.Length;
      }
    }

    using var sb = new ValueStringBuilder(stackalloc char[256]);
    while (!this.Eof) {
      if (!this.isSeekable_ && maxTokenLen > 1) {
        this.EnsureBufferedForPeek_(maxTokenLen);
      }
      var firstC = this.ReadChar();
      var originalOffset = this.Position;

      foreach (var endToken in endTokens) {
        if (endToken.Length > 0 && firstC == endToken[0]) {
          var matched = true;
          for (var i = 1; i < endToken.Length; ++i) {
            if (this.Eof || this.ReadChar() != endToken[i]) {
              this.Position = originalOffset;
              matched = false;
              break;
            }
          }

          if (matched) {
            goto Done;
          }
        }
      }

      sb.Append(firstC);
    }

    Done:
    return sb.ToString();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadUpTo(TextEncoding encodingType,
                         ReadOnlySpan<string> endTokens)
    => this.ReadUpTo(encodingType.GetEncoding(this.Endianness), endTokens);

  public string ReadUpTo(Encoding encoding, ReadOnlySpan<string> endTokens) {
    var maxTokenLen = 0;
    foreach (var t in endTokens) {
      if (t.Length > maxTokenLen) {
        maxTokenLen = t.Length;
      }
    }
    var maxTokenBytes = maxTokenLen > 1 ? encoding.GetMaxByteCount(maxTokenLen) : 0;

    using var sb = new ValueStringBuilder(stackalloc char[256]);
    Span<char> scalar = stackalloc char[2];
    Span<char> nextScalar = stackalloc char[2];
    int count;
    while (!this.Eof) {
      if (!this.isSeekable_ && maxTokenBytes > 0) {
        this.EnsureBufferedForPeek_(maxTokenBytes);
      }
      if ((count = this.ReadNextScalarChars_(encoding, scalar)) <= 0) {
        break;
      }
      var originalOffset = this.Position;

      foreach (var endToken in endTokens) {
        if (endToken.Length < count) {
          continue;
        }

        var prefixMatches = true;
        for (var i = 0; i < count; ++i) {
          if (scalar[i] != endToken[i]) {
            prefixMatches = false;
            break;
          }
        }

        if (!prefixMatches) {
          continue;
        }

        var matched = true;
        var posInToken = count;
        while (posInToken < endToken.Length) {
          var nextCount = !this.Eof
              ? this.ReadNextScalarChars_(encoding, nextScalar)
              : 0;
          if (nextCount == 0 || posInToken + nextCount > endToken.Length) {
            matched = false;
            break;
          }

          for (var i = 0; i < nextCount; ++i) {
            if (nextScalar[i] != endToken[posInToken + i]) {
              matched = false;
              break;
            }
          }

          if (!matched) {
            break;
          }

          posInToken += nextCount;
        }

        if (matched) {
          goto Done;
        }

        this.Position = originalOffset;
      }

      for (var i = 0; i < count; ++i) {
        sb.Append(scalar[i]);
      }
    }

    Done:
    return sb.ToString();
  }


  // Read Line

  public string ReadLine() {
    if (this.TryGetActiveWindowSpan_(out var span)) {
      var scanOffset = 0;
      while (scanOffset < span.Length) {
        var relIdx = span.Slice(scanOffset).IndexOfAny((byte) '\n', (byte) '\r');
        if (relIdx < 0) {
          if (this.hasDirectMemory_ ||
              this.AbsolutePositionInternal_ + span.Length >= this.currentScopeEnd_) {
            this.windowPos_ += span.Length;
            return DecodeAsciiSlice_(span);
          }
          break;
        }

        var idx = scanOffset + relIdx;
        if (span[idx] == (byte) '\n') {
          this.windowPos_ += idx + 1;
          return idx == 0 ? string.Empty : DecodeAsciiSlice_(span.Slice(0, idx));
        }

        // Found '\r': check if '\r\n' inside current window
        if (idx + 1 < span.Length) {
          if (span[idx + 1] == (byte) '\n') {
            this.windowPos_ += idx + 2;
            return idx == 0 ? string.Empty : DecodeAsciiSlice_(span.Slice(0, idx));
          }

          // Standalone '\r' stays part of line
          scanOffset = idx + 1;
          continue;
        }

        // '\r' at very end of direct memory: EOF
        if (this.hasDirectMemory_) {
          this.windowPos_ += span.Length;
          return DecodeAsciiSlice_(span);
        }

        // '\r' at very end of window: let ReadUpTo handle EOF/chunk boundary safely
        break;
      }
    } else if (this.Eof) {
      return string.Empty;
    }

    return this.ReadUpTo(TextReaderConstants.NEWLINE_STRINGS);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadLine(TextEncoding encodingType)
    => this.ReadLine(encodingType.GetEncoding(this.Endianness));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadLine(Encoding encoding)
    => this.ReadUpTo(encoding, TextReaderConstants.NEWLINE_STRINGS);


  // String
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(string expectedValue)
    => this.AssertString(expectedValue.AsSpan());

  public void AssertString(ReadOnlySpan<char> expectedValue) {
    var count = expectedValue.Length;
    if (count == 0) {
      return;
    }

    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= count) {
      var raw = new ReadOnlySpan<byte>(this.windowArray_, pos, count);
      if (raw.IndexOf((byte) 0) < 0 &&
          expectedValue.IndexOf('\0') < 0 &&
          AreAsciiBytesEqual_(raw, expectedValue)) {
        this.windowPos_ = pos + count;
        return;
      }
    }

    this.AssertCanReadElements_(count, 1);
    char[]? rented = null;
    Span<char> buffer = count <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[count]
        : (rented = ArrayPool<char>.Shared.Rent(count)).AsSpan(0, count);

    try {
      this.ReadChars(buffer);
      SchemaBinaryReader.AssertStrings_(
          expectedValue.TrimNt(),
          buffer.TrimNt());
    } finally {
      if (rented != null) {
        ArrayPool<char>.Shared.Return(rented);
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(TextEncoding encodingType, string expectedValue)
    => this.AssertString(encodingType, expectedValue.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(
      TextEncoding encodingType,
      ReadOnlySpan<char> expectedValue)
    => this.AssertString(encodingType.GetEncoding(this.Endianness), expectedValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(Encoding encoding, string expectedValue)
    => this.AssertString(encoding, expectedValue.AsSpan());

  public void AssertString(Encoding encoding, ReadOnlySpan<char> expectedValue) {
    var charCount = expectedValue.Length;
    if (charCount == 0) {
      return;
    }

    this.AssertCanReadElements_(charCount, 1);
    char[]? rented = null;
    Span<char> buffer = charCount <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[charCount]
        : (rented = ArrayPool<char>.Shared.Rent(charCount)).AsSpan(0, charCount);

    try {
      this.ReadChars(encoding, buffer);
      SchemaBinaryReader.AssertStrings_(
          expectedValue.TrimNt(),
          buffer.TrimNt());
    } finally {
      if (rented != null) {
        ArrayPool<char>.Shared.Return(rented);
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static bool AreAsciiBytesEqual_(
      ReadOnlySpan<byte> raw,
      ReadOnlySpan<char> expected) {
#if NET8_0_OR_GREATER
    return System.Text.Ascii.Equals(raw, expected);
#else
    for (var i = 0; i < raw.Length; ++i) {
      var b = raw[i];
      if (b > 0x7F || (char) b != expected[i]) {
        return false;
      }
    }
    return true;
#endif
  }

  public string ReadString(long count) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(nameof(count));
    }

    if (count == 0) {
      return string.Empty;
    }

    this.AssertCanReadElements_(count, 1);
    var intCount = checked((int) count);
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= intCount) {
      var slice = new ReadOnlySpan<byte>(this.windowArray_, pos, intCount);
      this.windowPos_ = pos + intCount;
      var zeroIdx = slice.IndexOf((byte) 0);
      if (zeroIdx >= 0) {
        slice = slice.Slice(0, zeroIdx);
      }
      return DecodeAsciiSlice_(slice);
    }

    char[]? rented = null;
    Span<char> buffer = intCount <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[intCount]
        : (rented = ArrayPool<char>.Shared.Rent(intCount)).AsSpan(0, intCount);

    try {
      this.ReadChars(buffer);
      return buffer.TrimNt().ToString();
    } finally {
      if (rented != null) {
        ArrayPool<char>.Shared.Return(rented);
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadString(TextEncoding encodingType, long charCount)
    => this.ReadString(encodingType.GetEncoding(this.Endianness), charCount);

  public string ReadString(Encoding encoding, long charCount) {
    if (charCount < 0) {
      throw new ArgumentOutOfRangeException(nameof(charCount));
    }

    if (charCount == 0) {
      return string.Empty;
    }

    this.AssertCanReadElements_(charCount, 1);
    var intCount = checked((int) charCount);
    if (encoding.IsSingleByte) {
      var pos = this.windowPos_;
      if (this.windowAvailableEnd_ - pos >= intCount) {
        var slice = new ReadOnlySpan<byte>(this.windowArray_, pos, intCount);
        this.windowPos_ = pos + intCount;
        var zeroIdx = slice.IndexOf((byte) 0);
        if (zeroIdx >= 0) {
          slice = slice.Slice(0, zeroIdx);
        }
        return slice.IsEmpty ? string.Empty : encoding.GetString(slice);
      }

      if (this.hasDirectMemory_ &&
          this.TryReadDirectSpan_(intCount, out var directSlice)) {
        var zeroIdx = directSlice.IndexOf((byte) 0);
        if (zeroIdx >= 0) {
          directSlice = directSlice.Slice(0, zeroIdx);
        }
        return directSlice.IsEmpty ? string.Empty : encoding.GetString(directSlice);
      }
    }

    char[]? rented = null;
    Span<char> buffer = intCount <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[intCount]
        : (rented = ArrayPool<char>.Shared.Rent(intCount)).AsSpan(0, intCount);

    try {
      this.ReadChars(encoding, buffer);
      return buffer.TrimNt().ToString();
    } finally {
      if (rented != null) {
        ArrayPool<char>.Shared.Return(rented);
      }
    }
  }

  private static string FormatFixedString_(
      ReadOnlySpan<char> chars,
      char padChar,
      bool trimPadding)
    => TrimFixedString_(chars, padChar, trimPadding).ToString();

  private static ReadOnlySpan<char> TrimFixedString_(
      ReadOnlySpan<char> chars,
      char padChar,
      bool trimPadding) {
    if (!trimPadding) {
      return chars;
    }

    var nullIdx = chars.IndexOf('\0');
    if (nullIdx >= 0) {
      chars = chars.Slice(0, nullIdx);
    }

    if (padChar != '\0') {
      var end = chars.Length;
      while (end > 0 && chars[end - 1] == padChar) {
        --end;
      }
      chars = chars.Slice(0, end);
    }

    return chars;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadStringWithExactCharCount(
      long charCount,
      char padChar,
      bool trimPadding = true)
    => this.ReadStringWithExactCharCount(
        TextEncoding.Ascii,
        charCount,
        padChar,
        trimPadding);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadStringWithExactCharCount(
      TextEncoding encodingType,
      long charCount,
      char padChar,
      bool trimPadding = true)
    => this.ReadStringWithExactCharCount(
        encodingType.GetEncoding(this.Endianness),
        charCount,
        padChar,
        trimPadding);

  public string ReadStringWithExactCharCount(
      Encoding encoding,
      long charCount,
      char padChar,
      bool trimPadding = true) {
    if (charCount < 0) {
      throw new ArgumentOutOfRangeException(nameof(charCount));
    }

    if (charCount == 0) {
      return string.Empty;
    }

    this.AssertCanReadElements_(charCount, 1);
    var intCount = checked((int) charCount);
    if (encoding.IsSingleByte) {
      var pos = this.windowPos_;
      if (this.windowAvailableEnd_ - pos >= intCount) {
        var rawSlice = new ReadOnlySpan<byte>(this.windowArray_, pos, intCount);
        this.windowPos_ = pos + intCount;
        return DecodeStringWithExactByteCountFromSpan_(
            encoding,
            rawSlice,
            padChar,
            trimPadding);
      }

      if (this.hasDirectMemory_ &&
          this.TryReadDirectSpan_(intCount, out var directSlice)) {
        return DecodeStringWithExactByteCountFromSpan_(
            encoding,
            directSlice,
            padChar,
            trimPadding);
      }
    }

    char[]? rented = null;
    Span<char> buffer = intCount <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[intCount]
        : (rented = ArrayPool<char>.Shared.Rent(intCount)).AsSpan(0, intCount);

    try {
      this.ReadChars(encoding, buffer);
      return FormatFixedString_(buffer, padChar, trimPadding);
    } finally {
      if (rented != null) {
        ArrayPool<char>.Shared.Return(rented);
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertStringWithExactByteCount(
      long byteCount,
      string expectedValue,
      char padChar = '\0',
      bool trimPadding = true)
    => this.AssertStringWithExactByteCount(
        TextEncoding.Ascii,
        byteCount,
        expectedValue.AsSpan(),
        padChar,
        trimPadding);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertStringWithExactByteCount(
      long byteCount,
      ReadOnlySpan<char> expectedValue,
      char padChar = '\0',
      bool trimPadding = true)
    => this.AssertStringWithExactByteCount(
        TextEncoding.Ascii,
        byteCount,
        expectedValue,
        padChar,
        trimPadding);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertStringWithExactByteCount(
      TextEncoding encodingType,
      long byteCount,
      string expectedValue,
      char padChar = '\0',
      bool trimPadding = true)
    => this.AssertStringWithExactByteCount(
        encodingType.GetEncoding(this.Endianness),
        byteCount,
        expectedValue.AsSpan(),
        padChar,
        trimPadding);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertStringWithExactByteCount(
      TextEncoding encodingType,
      long byteCount,
      ReadOnlySpan<char> expectedValue,
      char padChar = '\0',
      bool trimPadding = true)
    => this.AssertStringWithExactByteCount(
        encodingType.GetEncoding(this.Endianness),
        byteCount,
        expectedValue,
        padChar,
        trimPadding);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertStringWithExactByteCount(
      Encoding encoding,
      long byteCount,
      string expectedValue,
      char padChar = '\0',
      bool trimPadding = true)
    => this.AssertStringWithExactByteCount(
        encoding,
        byteCount,
        expectedValue.AsSpan(),
        padChar,
        trimPadding);

  public void AssertStringWithExactByteCount(
      Encoding encoding,
      long byteCount,
      ReadOnlySpan<char> expectedValue,
      char padChar = '\0',
      bool trimPadding = true) {
    if (byteCount < 0) {
      throw new ArgumentOutOfRangeException(nameof(byteCount));
    }

    if (byteCount == 0) {
      SchemaBinaryReader.AssertStrings_(
          expectedValue,
          ReadOnlySpan<char>.Empty);
      return;
    }

    var intBytes = checked((int) byteCount);
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= intBytes) {
      var rawSpan = new ReadOnlySpan<byte>(this.windowArray_, pos, intBytes);
      this.windowPos_ = pos + intBytes;
      AssertStringWithExactByteCountFromSpan_(
          encoding,
          rawSpan,
          expectedValue,
          padChar,
          trimPadding);
      return;
    }

    this.AssertCanReadElements_(byteCount, 1);
    if (intBytes <= MAX_STACKALLOC_COUNT_) {
      Span<byte> buf = stackalloc byte[intBytes];
      this.ReadBytesCore_(buf);
      AssertStringWithExactByteCountFromSpan_(
          encoding,
          buf,
          expectedValue,
          padChar,
          trimPadding);
      return;
    }

    var rentedBytes = ArrayPool<byte>.Shared.Rent(intBytes);
    try {
      var buf = rentedBytes.AsSpan(0, intBytes);
      this.ReadBytesCore_(buf);
      AssertStringWithExactByteCountFromSpan_(
          encoding,
          buf,
          expectedValue,
          padChar,
          trimPadding);
    } finally {
      ArrayPool<byte>.Shared.Return(rentedBytes);
    }
  }

  private static void AssertStringWithExactByteCountFromSpan_(
      Encoding encoding,
      ReadOnlySpan<byte> byteSpan,
      ReadOnlySpan<char> expectedValue,
      char padChar,
      bool trimPadding) {
    var maxChars = encoding.GetMaxCharCount(byteSpan.Length);
    char[]? rentedChars = null;
    Span<char> charBuffer = maxChars <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[maxChars]
        : (rentedChars = ArrayPool<char>.Shared.Rent(maxChars))
          .AsSpan(0, maxChars);

    try {
      var charCount = encoding.GetChars(byteSpan, charBuffer);
      var actual = TrimFixedString_(
          charBuffer.Slice(0, charCount),
          padChar,
          trimPadding);
      SchemaBinaryReader.AssertStrings_(expectedValue, actual);
    } finally {
      if (rentedChars != null) {
        ArrayPool<char>.Shared.Return(rentedChars);
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadStringWithExactByteCount(
      long byteCount,
      char padChar = '\0',
      bool trimPadding = true)
    => this.ReadStringWithExactByteCount(
        TextEncoding.Ascii,
        byteCount,
        padChar,
        trimPadding);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadStringWithExactByteCount(
      TextEncoding encodingType,
      long byteCount,
      char padChar = '\0',
      bool trimPadding = true)
    => this.ReadStringWithExactByteCount(
        encodingType.GetEncoding(this.Endianness),
        byteCount,
        padChar,
        trimPadding);

  private static string DecodeStringWithExactByteCountFromSpan_(
      Encoding encoding,
      ReadOnlySpan<byte> byteSpan,
      char padChar,
      bool trimPadding) {
    if (!trimPadding) {
      return byteSpan.IsEmpty ? string.Empty : encoding.GetString(byteSpan);
    }

    // Pre-decode byte trimming is exact when null/pad bytes map 1:1 to chars
    // without being able to collide with multi-byte trail bytes.
    if (encoding.IsSingleByte ||
        (encoding.CodePage == 65001 && padChar <= 0x7F)) {
      var nullIdx = byteSpan.IndexOf((byte) 0);
      if (nullIdx >= 0) {
        byteSpan = byteSpan.Slice(0, nullIdx);
      }
      if (padChar != '\0') {
        byte padByte;
        if (padChar <= 0x7F) {
          padByte = (byte) padChar;
        } else {
          Span<char> padCharBuf = stackalloc char[1];
          padCharBuf[0] = padChar;
          Span<byte> padUnitBuf = stackalloc byte[4];
          encoding.GetBytes(padCharBuf, padUnitBuf);
          padByte = padUnitBuf[0];
        }
#if NET8_0_OR_GREATER
        byteSpan = byteSpan.TrimEnd(padByte);
#else
        var end = byteSpan.Length;
        while (end > 0 && byteSpan[end - 1] == padByte) {
          --end;
        }
        byteSpan = byteSpan.Slice(0, end);
#endif
      }
      return byteSpan.IsEmpty ? string.Empty : encoding.GetString(byteSpan);
    }

    var maxChars = encoding.GetMaxCharCount(byteSpan.Length);
    char[]? rentedChars = null;
    Span<char> charBuffer = maxChars <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[maxChars]
        : (rentedChars = ArrayPool<char>.Shared.Rent(maxChars)).AsSpan(0, maxChars);

    try {
      var charCount = encoding.GetChars(byteSpan, charBuffer);
      return FormatFixedString_(
          charBuffer.Slice(0, charCount),
          padChar,
          trimPadding);
    } finally {
      if (rentedChars != null) {
        ArrayPool<char>.Shared.Return(rentedChars);
      }
    }
  }

  public string ReadStringWithExactByteCount(
      Encoding encoding,
      long byteCount,
      char padChar = '\0',
      bool trimPadding = true) {
    if (byteCount < 0) {
      throw new ArgumentOutOfRangeException(nameof(byteCount));
    }

    if (byteCount == 0) {
      return string.Empty;
    }

    var intBytes = checked((int) byteCount);
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= intBytes) {
      var rawSpan = new ReadOnlySpan<byte>(this.windowArray_, pos, intBytes);
      this.windowPos_ = pos + intBytes;
      return DecodeStringWithExactByteCountFromSpan_(
          encoding,
          rawSpan,
          padChar,
          trimPadding);
    }

    if (this.hasDirectMemory_ &&
        this.TryReadDirectSpan_(intBytes, out var directSpan)) {
      return DecodeStringWithExactByteCountFromSpan_(
          encoding,
          directSpan,
          padChar,
          trimPadding);
    }

    this.AssertCanReadElements_(byteCount, 1);

    byte[]? rentedBytes = null;
    Span<byte> byteBuffer = intBytes <= MAX_STACKALLOC_COUNT_
        ? stackalloc byte[intBytes]
        : (rentedBytes = ArrayPool<byte>.Shared.Rent(intBytes)).AsSpan(0, intBytes);

    try {
      this.ReadBytesCore_(byteBuffer);
      return DecodeStringWithExactByteCountFromSpan_(
          encoding,
          byteBuffer,
          padChar,
          trimPadding);
    } finally {
      if (rentedBytes != null) {
        ArrayPool<byte>.Shared.Return(rentedBytes);
      }
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNullTerminatedString(string expectedValue)
    => this.AssertNullTerminatedString(expectedValue.AsSpan());

  public void AssertNullTerminatedString(ReadOnlySpan<char> expectedValue) {
    if (this.TryGetActiveWindowSpan_(out var span)) {
      var zeroIdx = span.IndexOf((byte) 0);
      if (zeroIdx >= 0) {
        var rawSlice = span.Slice(0, zeroIdx);
        if (AreAsciiBytesEqual_(rawSlice, expectedValue)) {
          this.windowPos_ += zeroIdx + 1;
          return;
        }
        this.windowPos_ += zeroIdx + 1;
        AssertAsciiBytesEqual_(rawSlice, expectedValue);
        return;
      }

      if (this.hasDirectMemory_ ||
          this.AbsolutePositionInternal_ + span.Length >= this.currentScopeEnd_) {
        this.windowPos_ += span.Length;
        AssertAsciiBytesEqual_(span, expectedValue);
        return;
      }
    } else if (this.Eof) {
      SchemaBinaryReader.AssertStrings_(expectedValue, ReadOnlySpan<char>.Empty);
      return;
    }

    var rented = this.GatherByteZeroTerminatedSlow_(out var len);
    try {
      AssertAsciiBytesEqual_(rented.AsSpan(0, len), expectedValue);
    } finally {
      ArrayPool<byte>.Shared.Return(rented);
    }
  }

  private static void AssertAsciiBytesEqual_(
      ReadOnlySpan<byte> rawBytes,
      ReadOnlySpan<char> expectedValue) {
    if (rawBytes.IsEmpty) {
      SchemaBinaryReader.AssertStrings_(expectedValue, ReadOnlySpan<char>.Empty);
      return;
    }

    char[]? rentedChars = null;
    Span<char> chars = rawBytes.Length <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[rawBytes.Length]
        : (rentedChars = ArrayPool<char>.Shared.Rent(rawBytes.Length))
          .AsSpan(0, rawBytes.Length);
    try {
      for (var i = 0; i < rawBytes.Length; ++i) {
        var b = rawBytes[i];
        chars[i] = b <= 0x7F ? (char) b : '?';
      }
      SchemaBinaryReader.AssertStrings_(expectedValue, chars);
    } finally {
      if (rentedChars != null) {
        ArrayPool<char>.Shared.Return(rentedChars);
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadNullTerminatedString() => this.ReadUpTo('\0');


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNullTerminatedString(TextEncoding encodingType,
                                         string expectedValue)
    => this.AssertNullTerminatedString(
        encodingType.GetEncoding(this.Endianness),
        expectedValue.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNullTerminatedString(TextEncoding encodingType,
                                         ReadOnlySpan<char> expectedValue)
    => this.AssertNullTerminatedString(
        encodingType.GetEncoding(this.Endianness),
        expectedValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadNullTerminatedString(TextEncoding encodingType)
    => this.ReadNullTerminatedString(encodingType.GetEncoding(this.Endianness));


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNullTerminatedString(Encoding encoding, string expectedValue)
    => this.AssertNullTerminatedString(encoding, expectedValue.AsSpan());

  public void AssertNullTerminatedString(
      Encoding encoding,
      ReadOnlySpan<char> expectedValue) {
    if (IsByteZeroTerminatedEncoding_(encoding)) {
      if (this.TryGetActiveWindowSpan_(out var span)) {
        var zeroIdx = span.IndexOf((byte) 0);
        if (zeroIdx >= 0) {
          this.windowPos_ += zeroIdx + 1;
          AssertDecodedBytesEqual_(encoding, span.Slice(0, zeroIdx), expectedValue);
          return;
        }
        if (this.hasDirectMemory_ ||
            this.AbsolutePositionInternal_ + span.Length >= this.currentScopeEnd_) {
          this.windowPos_ += span.Length;
          AssertDecodedBytesEqual_(encoding, span, expectedValue);
          return;
        }
      } else if (this.Eof) {
        SchemaBinaryReader.AssertStrings_(expectedValue, ReadOnlySpan<char>.Empty);
        return;
      }

      var rented = this.GatherByteZeroTerminatedSlow_(out var len);
      try {
        AssertDecodedBytesEqual_(encoding, rented.AsSpan(0, len), expectedValue);
      } finally {
        ArrayPool<byte>.Shared.Return(rented);
      }
      return;
    }

    if (IsUtf16Encoding_(encoding) && this.TryGetActiveWindowSpan_(out var rawSpan)) {
      var evenBytes = rawSpan.Length & ~1;
      if (evenBytes >= 2) {
        var byteSpan = rawSpan.Slice(0, evenBytes);
        var ushortIdx = MemoryMarshal.Cast<byte, ushort>(byteSpan).IndexOf((ushort) 0);
        if (ushortIdx >= 0) {
          var strByteLen = ushortIdx * 2;
          this.windowPos_ += strByteLen + 2;
          AssertDecodedBytesEqual_(encoding, byteSpan.Slice(0, strByteLen), expectedValue);
          return;
        }
      }
      if (this.hasDirectMemory_ ||
          (this.isArrayBacked_ &&
           this.AbsolutePositionInternal_ + rawSpan.Length >= this.currentScopeEnd_)) {
        this.windowPos_ += rawSpan.Length;
        AssertDecodedBytesEqual_(
            encoding,
            rawSpan.Length < 2 ? ReadOnlySpan<byte>.Empty : rawSpan.Slice(0, evenBytes),
            expectedValue);
        return;
      }
    }

    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.AppendUpToScalar_(encoding, '\0', ref sb);
      SchemaBinaryReader.AssertStrings_(expectedValue, sb.AsSpan());
    } finally {
      sb.Dispose();
    }
  }

  private static void AssertDecodedBytesEqual_(
      Encoding encoding,
      ReadOnlySpan<byte> rawBytes,
      ReadOnlySpan<char> expectedValue) {
    if (rawBytes.IsEmpty) {
      SchemaBinaryReader.AssertStrings_(expectedValue, ReadOnlySpan<char>.Empty);
      return;
    }

    var maxChars = encoding.GetMaxCharCount(rawBytes.Length);
    char[]? rentedChars = null;
    Span<char> chars = maxChars <= MAX_STACKALLOC_COUNT_
        ? stackalloc char[maxChars]
        : (rentedChars = ArrayPool<char>.Shared.Rent(maxChars)).AsSpan(0, maxChars);
    try {
      var actualCharCount = encoding.GetChars(rawBytes, chars);
      SchemaBinaryReader.AssertStrings_(
          expectedValue,
          chars.Slice(0, actualCharCount));
    } finally {
      if (rentedChars != null) {
        ArrayPool<char>.Shared.Return(rentedChars);
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadNullTerminatedString(Encoding encoding)
    => this.ReadUpTo(encoding, '\0');
}