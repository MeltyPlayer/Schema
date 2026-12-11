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
    => this.WriteChar(StringEncodingType.ASCII, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteChars(ReadOnlySpan<char> values)
    => this.WriteChars(StringEncodingType.ASCII, values);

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
    => this.WriteString(StringEncodingType.ASCII, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(StringEncodingType encodingType, string value)
    => this.WriteChars(encodingType, value.AsSpan());


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringNT(string value)
    => this.WriteStringNT(StringEncodingType.ASCII, value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteStringNT(StringEncodingType encodingType, string value) {
    this.WriteString(encodingType, value);
    this.WriteChar(encodingType, '\0');
  }

  public void WriteStringWithExactLength(string value, int length)
    => this.WriteStringWithExactLength(StringEncodingType.ASCII,
                                       value,
                                       length);

  public void WriteStringWithExactLength(
      StringEncodingType encodingType,
      string value,
      int length) {
    if (length <= 0) {
      return;
    }

    var encoding = encodingType.GetEncoding(this.Endianness);
    byte[]? rentedBuffer = null;
    Span<byte> buffer = length <= MAX_STACKALLOC_BYTE_COUNT_
        ? stackalloc byte[length]
        : (rentedBuffer = ArrayPool<byte>.Shared.Rent(length)).AsSpan(
            0,
            length);

    try {
      var bytesUsed = 0;
      var charIndex = 0;
      while (charIndex < value.Length) {
        var charCount =
            charIndex + 1 < value.Length &&
            char.IsSurrogatePair(value[charIndex], value[charIndex + 1])
                ? 2
                : 1;
        var scalarSpan = value.AsSpan(charIndex, charCount);
        var neededBytes = encoding.GetByteCount(scalarSpan);
        if (bytesUsed + neededBytes > length) {
          break;
        }

        bytesUsed += encoding.GetBytes(scalarSpan, buffer.Slice(bytesUsed));
        charIndex += charCount;
      }

      if (bytesUsed < length) {
        buffer.Slice(bytesUsed).Clear();
      }

      this.WriteBytes(buffer);
    } finally {
      if (rentedBuffer != null) {
        ArrayPool<byte>.Shared.Return(rentedBuffer);
      }
    }
  }
}