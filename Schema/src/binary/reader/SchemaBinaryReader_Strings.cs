using System;
using System.Buffers;
using System.Runtime.CompilerServices;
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
    var newArray = new char[count];
    this.ReadChars(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadChars(Span<char> dst) {
    if (dst.Length == 0) {
      return;
    }

    // Reading a byte span and then copying them individually was found to be faster in benchmarking.
    byte[]? rentedBytes = null;
    Span<byte> bytes = dst.Length <= MAX_STACKALLOC_COUNT_
        ? stackalloc byte[dst.Length]
        : (rentedBytes = ArrayPool<byte>.Shared.Rent(dst.Length)).AsSpan(
            0,
            dst.Length);

    try {
      this.ReadBytes(bytes);

      for (var i = 0; i < dst.Length; ++i) {
        var b = bytes[i];
        dst[i] = b <= 0x7F ? (char) b : '?';
      }
    } finally {
      if (rentedBytes != null) {
        ArrayPool<byte>.Shared.Return(rentedBytes);
      }
    }
  }


  // Enum encoded Chars
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertChar(StringEncodingType encodingType, char expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadChar(encodingType));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char ReadChar(StringEncodingType encodingType)
    => this.ReadChar(encodingType.GetEncoding(this.Endianness));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char[] ReadChars(StringEncodingType encodingType, long count)
    => this.ReadChars(encodingType.GetEncoding(this.Endianness), count);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadChars(StringEncodingType encodingType, Span<char> dst)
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
    var newArray = new char[count];
    this.ReadChars(encoding, newArray);
    return newArray;
  }

  public unsafe void ReadChars(Encoding encoding, Span<char> dst) {
    if (dst.Length == 0) {
      return;
    }

    var basePosition = this.Position;
    var remaining = this.Length - basePosition;
    var maxByteCount = encoding.GetMaxByteCount(dst.Length);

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

      var decoder = encoding.GetDecoder();
      fixed (byte* bufferPtr = buffer)
      fixed (char* dstPtr = dst) {
        decoder.Convert(bufferPtr,
                        bytesRead,
                        dstPtr,
                        dst.Length,
                        bytesRead == remaining,
                        out var bytesUsed,
                        out var charsUsed,
                        out _);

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
    var basePosition = this.Position;
    var remaining = this.Length - basePosition;
    var maxByteCount = encoding.GetMaxByteCount(dst.Length);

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

      var isAtStreamEnd = bytesRead == remaining;
      var decoder = encoding.GetDecoder();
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
    var remainingCharacters = this.Length - this.Position;

    using var sb = new ValueStringBuilder(stackalloc char[256]);
    char c;
    while ((remainingCharacters--) > 0 && (c = this.ReadChar()) != endToken) {
      sb.Append(c);
    }

    return sb.ToString();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadUpTo(StringEncodingType encodingType, char endToken)
    => this.ReadUpTo(encodingType.GetEncoding(this.Endianness), endToken);

  public string ReadUpTo(Encoding encoding, char endToken) {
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
  public string ReadUpTo(StringEncodingType encodingType,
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
    using var sb = new ValueStringBuilder(stackalloc char[256]);
    while (!this.Eof) {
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
  public string ReadUpTo(StringEncodingType encodingType,
                         ReadOnlySpan<string> endTokens)
    => this.ReadUpTo(encodingType.GetEncoding(this.Endianness), endTokens);

  public string ReadUpTo(Encoding encoding, ReadOnlySpan<string> endTokens) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);
    Span<char> scalar = stackalloc char[2];
    Span<char> nextScalar = stackalloc char[2];
    int count;
    while (!this.Eof && (count = this.ReadNextScalarChars_(encoding, scalar)) > 0) {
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

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadLine()
    => this.ReadUpTo(TextReaderConstants.NEWLINE_STRINGS);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadLine(StringEncodingType encodingType)
    => this.ReadLine(encodingType.GetEncoding(this.Endianness));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadLine(Encoding encoding)
    => this.ReadUpTo(encoding, TextReaderConstants.NEWLINE_STRINGS);


  // String
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(string expectedValue)
    => SchemaBinaryReader.AssertStrings_(
        expectedValue.TrimNt(),
        this.ReadString(expectedValue.Length).AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(StringEncodingType encodingType,
                           string expectedValue)
    => this.AssertString(encodingType.GetEncoding(this.Endianness),
                         expectedValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(Encoding encoding, string expectedValue)
    => SchemaBinaryReader.AssertStrings_(
        expectedValue.TrimNt(),
        this.ReadString(encoding, expectedValue.Length).AsSpan());

  public string ReadString(long count) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(nameof(count));
    }

    if (count == 0) {
      return string.Empty;
    }

    this.AssertCanReadElements_(count, 1);
    var intCount = checked((int) count);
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
  public string ReadString(StringEncodingType encodingType, long charCount)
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


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNullTerminatedString(string expectedValue)
    => SchemaBinaryReader.AssertStrings_(
        expectedValue.AsSpan(),
        // TODO: Consider removing an allocation here
        this.ReadNullTerminatedString().AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadNullTerminatedString() => this.ReadUpTo('\0');


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNullTerminatedString(StringEncodingType encodingType,
                                         string expectedValue)
    => this.AssertNullTerminatedString(
        encodingType.GetEncoding(this.Endianness),
        expectedValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadNullTerminatedString(StringEncodingType encodingType)
    => this.ReadNullTerminatedString(encodingType.GetEncoding(this.Endianness));


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNullTerminatedString(Encoding encoding, string expectedValue)
    => SchemaBinaryReader.AssertStrings_(
        expectedValue.AsSpan(),
        // TODO: Consider removing an allocation here
        this.ReadNullTerminatedString(encoding).AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public string ReadNullTerminatedString(Encoding encoding)
    => this.ReadUpTo(encoding, '\0');
}