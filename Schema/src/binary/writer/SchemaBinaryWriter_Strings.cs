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
    => this.WriteChar(StringEncodingType.Ascii, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChars(ReadOnlySpan<char> values)
    => this.WriteChars(StringEncodingType.Ascii, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChar(StringEncodingType encodingType, char value)
    => this.WriteChar(encodingType.GetEncoding(this.Endianness), value);

  public unsafe void WriteChar(Encoding encoding, char value) {
    var ptr = &value;
    this.WriteChars(encoding, new ReadOnlySpan<char>(ptr, 1));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChars(
      StringEncodingType encodingType,
      ReadOnlySpan<char> values)
    => this.WriteChars(encodingType.GetEncoding(this.Endianness), values);

  public void WriteChars(Encoding encoding, ReadOnlySpan<char> values) {
    if (values.Length == 0) {
      return;
    }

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


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(string value)
    => this.WriteString(StringEncodingType.Ascii, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(ReadOnlySpan<char> values)
    => this.WriteString(StringEncodingType.Ascii, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(StringEncodingType encodingType, string value)
    => this.WriteChars(encodingType, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(
      StringEncodingType encodingType,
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
    => this.WriteNullTerminatedString(StringEncodingType.Ascii, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(ReadOnlySpan<char> values)
    => this.WriteNullTerminatedString(StringEncodingType.Ascii, values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(
      StringEncodingType encodingType,
      string value)
    => this.WriteNullTerminatedString(encodingType, value.AsSpan());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(
      StringEncodingType encodingType,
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
    this.WriteChar(encoding, '\0');
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(string value, int charCount)
    => this.WriteStringWithExactCharCount(
        StringEncodingType.Ascii,
        value.AsSpan(),
        charCount);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(ReadOnlySpan<char> values, int charCount)
    => this.WriteStringWithExactCharCount(
        StringEncodingType.Ascii,
        values,
        charCount);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      StringEncodingType encodingType,
      string value,
      int charCount)
    => this.WriteStringWithExactCharCount(
        encodingType,
        value.AsSpan(),
        charCount);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringWithExactCharCount(
      StringEncodingType encodingType,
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
      int charCount) {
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
        decodedCharsWritten = encoding.GetCharCount(encoded);
      } finally {
        if (rentedBytes != null) {
          ArrayPool<byte>.Shared.Return(rentedBytes);
        }
      }
    }

    var padCount = Math.Max(0, charCount - decodedCharsWritten);
    if (padCount > 0) {
      Span<char> nulSpan =
          stackalloc char[Math.Min(padCount, MAX_STACKALLOC_BYTE_COUNT_)];
      nulSpan.Clear();
      while (padCount > 0) {
        var chunkLen = Math.Min(padCount, nulSpan.Length);
        this.WriteChars(encoding, nulSpan.Slice(0, chunkLen));
        padCount -= chunkLen;
      }
    }
  }
}