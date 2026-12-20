using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;

using schema.binary.attributes;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  private const int MAX_STACKALLOC_BYTE_COUNT_ = 256;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChar(char value)
    => this.WriteChar(TextEncoding.Ascii, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChars(ReadOnlySpan<char> values)
    => this.WriteChars(TextEncoding.Ascii, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChar(TextEncoding encodingType, char value)
    => this.WriteChar(encodingType.GetEncoding(this.Endianness), value);

  public unsafe void WriteChar(Encoding encoding, char value) {
    var ptr = &value;
    this.WriteChars(encoding, new ReadOnlySpan<char>(ptr, 1));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChars(
      TextEncoding encodingType,
      ReadOnlySpan<char> values) {
    if (encodingType == TextEncoding.Ascii) {
      this.WriteAsciiChars_(values);
      return;
    }

    this.WriteChars(encodingType.GetEncoding(this.Endianness), values);
  }

  public void WriteChars(Encoding encoding, ReadOnlySpan<char> values) {
    if (values.Length == 0) {
      return;
    }

    if (encoding.CodePage == 20127) {
      this.WriteAsciiChars_(values);
      return;
    }

#if NET8_0_OR_GREATER
    var maxByteCount = encoding.GetMaxByteCount(values.Length);
    if (this.impl_.TryGetWriteSpan(maxByteCount, out var direct)) {
      var written = encoding.GetBytes(values, direct);
      this.impl_.AdvanceWriteSpan(written);
      return;
    }
#endif

    var byteCount = encoding.GetByteCount(values);
    byte[]? rentedBuffer = null;
    Span<byte> dstSpan = byteCount <= MAX_STACKALLOC_BYTE_COUNT_
        ? stackalloc byte[byteCount]
        : (rentedBuffer = ArrayPool<byte>.Shared.Rent(byteCount)).AsSpan(
            0,
            byteCount);

    try {
      encoding.GetBytes(values, dstSpan);
      this.WriteBytes(dstSpan);
    } finally {
      if (rentedBuffer != null) {
        ArrayPool<byte>.Shared.Return(rentedBuffer);
      }
    }
  }

  private void WriteAsciiChars_(ReadOnlySpan<char> values) {
    var len = values.Length;
    if (len == 0) {
      return;
    }

#if NET8_0_OR_GREATER
    if (this.impl_.TryGetWriteSpan(len, out var direct)) {
      if (System.Text.Ascii.FromUtf16(values, direct, out var written) !=
          OperationStatus.Done) {
        for (var i = written; i < len; ++i) {
          var c = values[i];
          direct[i] = c <= 0x7F ? (byte) c : (byte) '?';
        }
      }
      this.impl_.AdvanceWriteSpan(len);
      return;
    }
#endif

    Span<byte> chunk = stackalloc byte[MAX_STACKALLOC_BYTE_COUNT_];
    var offset = 0;
    while (offset < len) {
      var batch = Math.Min(MAX_STACKALLOC_BYTE_COUNT_, len - offset);
      for (var i = 0; i < batch; ++i) {
        var c = values[offset + i];
        chunk[i] = c <= 0x7F ? (byte) c : (byte) '?';
      }
      this.WriteBytes(chunk.Slice(0, batch));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(string value)
    => this.WriteString(TextEncoding.Ascii, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(ReadOnlySpan<char> values)
    => this.WriteString(TextEncoding.Ascii, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(TextEncoding encodingType, string value)
    => this.WriteChars(encodingType, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(
      TextEncoding encodingType,
      ReadOnlySpan<char> values)
    => this.WriteChars(encodingType, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(Encoding encoding, string value)
    => this.WriteChars(encoding, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(Encoding encoding, ReadOnlySpan<char> values)
    => this.WriteChars(encoding, values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(string value)
    => this.WriteNullTerminatedString(TextEncoding.Ascii, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(ReadOnlySpan<char> values)
    => this.WriteNullTerminatedString(TextEncoding.Ascii, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(
      TextEncoding encodingType,
      string value)
    => this.WriteNullTerminatedString(encodingType, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(
      TextEncoding encodingType,
      ReadOnlySpan<char> values)
    => this.WriteNullTerminatedString(
        encodingType.GetEncoding(this.Endianness),
        values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(Encoding encoding, string value)
    => this.WriteNullTerminatedString(encoding, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(
      Encoding encoding,
      ReadOnlySpan<char> values) {
    this.WriteChars(encoding, values);
    if (encoding.IsSingleByte || encoding.CodePage == 65001) {
      this.WriteByte(0);
    } else {
      this.WriteChar(encoding, '\0');
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(string value, int charCount)
    => this.WriteStringWithExactCharCount(
        TextEncoding.Ascii,
        value.AsSpan(),
        charCount);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(ReadOnlySpan<char> values, int charCount)
    => this.WriteStringWithExactCharCount(
        TextEncoding.Ascii,
        values,
        charCount);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      TextEncoding encodingType,
      string value,
      int charCount)
    => this.WriteStringWithExactCharCount(
        encodingType,
        value.AsSpan(),
        charCount);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      TextEncoding encodingType,
      ReadOnlySpan<char> values,
      int charCount)
    => this.WriteStringWithExactCharCount(
        encodingType.GetEncoding(this.Endianness),
        values,
        charCount);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      Encoding encoding,
      string value,
      int charCount)
    => this.WriteStringWithExactCharCount(encoding, value.AsSpan(), charCount);

  public void WriteStringWithExactCharCount(
      Encoding encoding,
      ReadOnlySpan<char> values,
      int charCount)
    => this.WriteStringWithExactCharCount(encoding, values, charCount, '\0');

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      string value,
      int charCount,
      char padChar)
    => this.WriteStringWithExactCharCount(
        TextEncoding.Ascii,
        value.AsSpan(),
        charCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      ReadOnlySpan<char> values,
      int charCount,
      char padChar)
    => this.WriteStringWithExactCharCount(
        TextEncoding.Ascii,
        values,
        charCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      TextEncoding encodingType,
      string value,
      int charCount,
      char padChar)
    => this.WriteStringWithExactCharCount(
        encodingType,
        value.AsSpan(),
        charCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      TextEncoding encodingType,
      ReadOnlySpan<char> values,
      int charCount,
      char padChar)
    => this.WriteStringWithExactCharCount(
        encodingType.GetEncoding(this.Endianness),
        values,
        charCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      Encoding encoding,
      string value,
      int charCount,
      char padChar)
    => this.WriteStringWithExactCharCount(
        encoding,
        value.AsSpan(),
        charCount,
        padChar);

  public void WriteStringWithExactCharCount(
      Encoding encoding,
      ReadOnlySpan<char> values,
      int charCount,
      char padChar) {
    if (charCount <= 0) {
      return;
    }

    var charsToWrite = Math.Min(values.Length, charCount);
    if (charsToWrite > 0 &&
        charsToWrite < values.Length &&
        char.IsSurrogatePair(values[charsToWrite - 1], values[charsToWrite])) {
      --charsToWrite;
    }

    var decodedCharsWritten = 0;
    if (charsToWrite > 0) {
      var source = values.Slice(0, charsToWrite);
      if (encoding.CodePage == 20127) {
        this.WriteAsciiChars_(source);
        decodedCharsWritten = charsToWrite;
      } else {
#if NET8_0_OR_GREATER
        var maxBytes = encoding.GetMaxByteCount(source.Length);
        if (this.impl_.TryGetWriteSpan(maxBytes, out var direct)) {
          var encodedCount = encoding.GetBytes(source, direct);
          this.impl_.AdvanceWriteSpan(encodedCount);
          decodedCharsWritten = encoding.IsSingleByte ||
                                encoding.CodePage is 1200 or 1201 or 12000 or 12001
              ? charsToWrite
              : encoding.GetCharCount(direct.Slice(0, encodedCount));
        } else {
#endif
          var byteCount = encoding.GetByteCount(source);
          byte[]? rentedBytes = null;
          Span<byte> encoded = byteCount <= MAX_STACKALLOC_BYTE_COUNT_
              ? stackalloc byte[byteCount]
              : (rentedBytes = ArrayPool<byte>.Shared.Rent(byteCount)).AsSpan(
                  0,
                  byteCount);
          try {
            encoding.GetBytes(source, encoded);
            this.WriteBytes(encoded);
            decodedCharsWritten = encoding.IsSingleByte ||
                                  encoding.CodePage is 1200 or 1201 or 12000 or 12001
                ? charsToWrite
                : encoding.GetCharCount(encoded);
          } finally {
            if (rentedBytes != null) {
              ArrayPool<byte>.Shared.Return(rentedBytes);
            }
          }
#if NET8_0_OR_GREATER
        }
#endif
      }
    }

    var padCount = Math.Max(0, charCount - decodedCharsWritten);
    if (padCount > 0) {
      if (padChar == '\0' && (encoding.IsSingleByte || encoding.CodePage == 65001)) {
        this.WriteZeros((uint) padCount);
        return;
      }

      if (encoding.CodePage == 20127) {
        this.WriteRepeated(padChar <= 0x7F ? (byte) padChar : (byte) '?', (uint) padCount);
        return;
      }

      Span<char> padSpan =
          stackalloc char[Math.Min(padCount, MAX_STACKALLOC_BYTE_COUNT_)];
      padSpan.Fill(padChar);
      while (padCount > 0) {
        var chunkLen = Math.Min(padCount, padSpan.Length);
        this.WriteChars(encoding, padSpan.Slice(0, chunkLen));
        padCount -= chunkLen;
      }
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactByteCount(
      string value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        TextEncoding.Ascii,
        value.AsSpan(),
        byteCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactByteCount(
      ReadOnlySpan<char> values,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        TextEncoding.Ascii,
        values,
        byteCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactByteCount(
      TextEncoding encodingType,
      string value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        encodingType,
        value.AsSpan(),
        byteCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactByteCount(
      TextEncoding encodingType,
      ReadOnlySpan<char> values,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        encodingType.GetEncoding(this.Endianness),
        values,
        byteCount,
        padChar);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactByteCount(
      Encoding encoding,
      string value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        encoding,
        value.AsSpan(),
        byteCount,
        padChar);

  public void WriteStringWithExactByteCount(
      Encoding encoding,
      ReadOnlySpan<char> values,
      int byteCount,
      char padChar = '\0') {
    if (byteCount < 0) {
      throw new ArgumentOutOfRangeException(nameof(byteCount));
    }

    var encodedByteCount = encoding.GetByteCount(values);
    if (encodedByteCount > byteCount) {
      throw new ArgumentException(
          $"Encoded string requires {encodedByteCount} byte(s), exceeding fixed byte count {byteCount}.",
          nameof(values));
    }

    var remainingBytes = byteCount - encodedByteCount;
    Span<byte> padUnitBuf = (remainingBytes > 0 && padChar != '\0')
        ? stackalloc byte[encoding.GetMaxByteCount(1)]
        : Span<byte>.Empty;
    var padUnitLen = 0;
    if (remainingBytes > 0 && padChar != '\0') {
      Span<char> singlePadChar = stackalloc char[1];
      singlePadChar[0] = padChar;
      padUnitLen = encoding.GetBytes(singlePadChar, padUnitBuf);
      if (remainingBytes % padUnitLen != 0) {
        throw new ArgumentException(
            $"Remaining byte count {remainingBytes} is not evenly divisible by pad character '{padChar}' width ({padUnitLen} bytes).",
            nameof(padChar));
      }
    }

#if NET8_0_OR_GREATER
    if (byteCount > 0 && this.impl_.TryGetWriteSpan(byteCount, out var direct)) {
      if (encodedByteCount > 0) {
        encoding.GetBytes(values, direct);
      }
      if (remainingBytes > 0) {
        var tail = direct.Slice(encodedByteCount, remainingBytes);
        if (padChar == '\0') {
          tail.Clear();
        } else if (padUnitLen == 1) {
          tail.Fill(padUnitBuf[0]);
        } else {
          var directPadUnit = padUnitBuf.Slice(0, padUnitLen);
          for (var p = 0; p < tail.Length; p += padUnitLen) {
            directPadUnit.CopyTo(tail.Slice(p));
          }
        }
      }
      this.impl_.AdvanceWriteSpan(byteCount);
      return;
    }
#endif

    if (encodedByteCount > 0) {
      byte[]? rentedBytes = null;
      Span<byte> encoded = encodedByteCount <= MAX_STACKALLOC_BYTE_COUNT_
          ? stackalloc byte[encodedByteCount]
          : (rentedBytes = ArrayPool<byte>.Shared.Rent(encodedByteCount))
              .AsSpan(0, encodedByteCount);
      try {
        encoding.GetBytes(values, encoded);
        this.WriteBytes(encoded);
      } finally {
        if (rentedBytes != null) {
          ArrayPool<byte>.Shared.Return(rentedBytes);
        }
      }
    }

    if (remainingBytes <= 0) {
      return;
    }

    if (padChar == '\0') {
      this.WriteZeros((uint) remainingBytes);
      return;
    }

    var padUnit = padUnitBuf.Slice(0, padUnitLen);
    if (padUnitLen == 1) {
      this.WriteRepeated(padUnit[0], (uint) remainingBytes);
      return;
    }

    while (remainingBytes > 0) {
      this.WriteBytes(padUnit);
      remainingBytes -= padUnitLen;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteLine() => this.WriteChar('\n');

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteLine(string value)
    => this.WriteLine(TextEncoding.Ascii, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteLine(ReadOnlySpan<char> values)
    => this.WriteLine(TextEncoding.Ascii, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteLine(TextEncoding encodingType, string value)
    => this.WriteLine(encodingType, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteLine(TextEncoding encodingType, ReadOnlySpan<char> values)
    => this.WriteLine(encodingType.GetEncoding(this.Endianness), values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteLine(Encoding encoding, string value)
    => this.WriteLine(encoding, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteLine(Encoding encoding, ReadOnlySpan<char> values) {
    this.WriteChars(encoding, values);
    if (encoding.IsSingleByte || encoding.CodePage == 65001) {
      this.WriteByte((byte) '\n');
    } else {
      this.WriteChar(encoding, '\n');
    }
  }
}