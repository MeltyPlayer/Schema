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

  public unsafe void WriteChar(StringEncodingType encodingType, char value) {
    var ptr = &value;
    var srcSpan = new Span<char>(ptr, 1);

    var encoding = encodingType.GetEncoding(this.Endianness);
    var byteCount = encoding.GetByteCount(srcSpan);
    Span<byte> dstSpan = stackalloc byte[byteCount];
    encoding.GetBytes(srcSpan, dstSpan);

    this.WriteBytes(dstSpan);
  }

  public void WriteChars(StringEncodingType encodingType,
                         ReadOnlySpan<char> values) {
    if (values.Length == 0) {
      return;
    }

    var encoding = encodingType.GetEncoding(this.Endianness);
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
  public void WriteString(StringEncodingType encodingType, string value)
    => this.WriteChars(encodingType, value.AsSpan());


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(string value)
    => this.WriteNullTerminatedString(StringEncodingType.Ascii, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteNullTerminatedString(
      StringEncodingType encodingType,
      string value) {
    this.WriteString(encodingType, value);
    this.WriteChar(encodingType, '\0');
  }

  public void WriteStringWithExactLength(string value, int charCount)
    => this.WriteStringWithExactLength(StringEncodingType.Ascii,
                                       value,
                                       charCount);

  public void WriteStringWithExactLength(
      StringEncodingType encodingType,
      string value,
      int charCount) {
    if (charCount <= 0) {
      return;
    }

    var charsToWrite = Math.Min(value.Length, charCount);
    if (charsToWrite > 0 &&
        charsToWrite < value.Length &&
        char.IsSurrogatePair(value[charsToWrite - 1], value[charsToWrite])) {
      --charsToWrite;
    }

    if (charsToWrite > 0) {
      this.WriteChars(encodingType, value.AsSpan(0, charsToWrite));
    }

    var padCount = charCount - charsToWrite;
    if (padCount > 0) {
      Span<char> nulSpan =
          stackalloc char[Math.Min(padCount, MAX_STACKALLOC_BYTE_COUNT_)];
      nulSpan.Clear();
      while (padCount > 0) {
        var chunkLen = Math.Min(padCount, nulSpan.Length);
        this.WriteChars(encodingType, nulSpan.Slice(0, chunkLen));
        padCount -= chunkLen;
      }
    }
  }
}