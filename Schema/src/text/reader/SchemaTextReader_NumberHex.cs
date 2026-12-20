using System;
#if NET8_0_OR_GREATER
using System.Buffers;
#endif
using System.Runtime.CompilerServices;

using schema.util.asserts;
using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public void AssertHexByte(byte expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexByte());

  public byte ReadHexByte()
    => this.ReadHexNumberWith_<byte, HexByteSpanParser>(allowSign: false);


  public void AssertHexSByte(sbyte expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexSByte());

  public sbyte ReadHexSByte()
    => this.ReadHexNumberWith_<sbyte, HexSByteSpanParser>(allowSign: true);


  public void AssertHexInt16(short expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexInt16());

  public short ReadHexInt16()
    => this.ReadHexNumberWith_<short, HexInt16SpanParser>(allowSign: true);

  public void AssertHexUInt16(ushort expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexUInt16());

  public ushort ReadHexUInt16()
    => this.ReadHexNumberWith_<ushort, HexUInt16SpanParser>(allowSign: false);


  public void AssertHexInt32(int expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexInt32());

  public int ReadHexInt32()
    => this.ReadHexNumberWith_<int, HexInt32SpanParser>(allowSign: true);


  public void AssertHexUInt32(uint expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexUInt32());

  public uint ReadHexUInt32()
    => this.ReadHexNumberWith_<uint, HexUInt32SpanParser>(allowSign: false);


  public void AssertHexInt64(long expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexInt64());

  public long ReadHexInt64()
    => this.ReadHexNumberWith_<long, HexInt64SpanParser>(allowSign: true);


  public void AssertHexUInt64(ulong expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexUInt64());

  public ulong ReadHexUInt64()
    => this.ReadHexNumberWith_<ulong, HexUInt64SpanParser>(allowSign: false);


  private static readonly string[] HEX_SPECIFIER_MATCHES_ = ["0x", "0X"];

  private static readonly char[] HEX_MATCHES = [
      '0', '1', '2', '3', '4', '5', '6', '7', '8', '9',
      'a', 'b', 'c', 'd', 'e', 'f',
      'A', 'B', 'C', 'D', 'E', 'F',
  ];

#if NET8_0_OR_GREATER
  private static readonly SearchValues<char> HEX_SEARCH_VALUES_ =
      SearchValues.Create(HEX_MATCHES);
#endif

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int CountHexPrefix_(ReadOnlySpan<char> window) {
#if NET8_0_OR_GREATER
    var idx = window.IndexOfAnyExcept(HEX_SEARCH_VALUES_);
    return idx < 0 ? window.Length : idx;
#else
    return CountMatchingAnyCharPrefix_(window, HEX_MATCHES);
#endif
  }

  private T ReadHexNumberWith_<T, TParser>(bool allowSign)
      where TParser : struct, ISpanValueParser<T> {
    this.SkipManyIfPresent(TextReaderConstants.WHITESPACE_CHARS);

    var window = this.impl_.EnsureContiguousWindow(4);
    if (!window.IsEmpty) {
      var offset = 0;
      var hasSign = allowSign && (window[0] == '-' || window[0] == '+');
      if (hasSign) {
        offset = 1;
      }

      var hasHexPrefix = offset + 1 < window.Length &&
                         window[offset] == '0' &&
                         (window[offset + 1] == 'x' || window[offset + 1] == 'X');
      if (hasHexPrefix) {
        offset += 2;
      }

      var digitSpan = window.Slice(offset);
      var hexLen = CountHexPrefix_(digitSpan);
      var atTokenEnd = offset + hexLen < window.Length ||
                       this.impl_.IsWindowAtEndOfStream;
      if (hexLen > 0 && atTokenEnd) {
        if (!hasSign) {
          var value = default(TParser).Parse(digitSpan.Slice(0, hexLen));
          this.impl_.AdvanceChars(offset + hexLen);
          return value;
        }

        if (!hasHexPrefix) {
          var value = default(TParser).Parse(window.Slice(0, 1 + hexLen));
          this.impl_.AdvanceChars(1 + hexLen);
          return value;
        }

        if (1 + hexLen <= 20) {
          Span<char> signedBuf = stackalloc char[1 + hexLen];
          signedBuf[0] = window[0];
          digitSpan.Slice(0, hexLen).CopyTo(signedBuf.Slice(1));
          var value = default(TParser).Parse(signedBuf);
          this.impl_.AdvanceChars(offset + hexLen);
          return value;
        }
      }
    }

    var sb = new ValueStringBuilder(stackalloc char[32]);
    try {
      if (allowSign && this.impl_.TryPeekChar(out var first) && first is '-' or '+') {
        this.ReadChar();
        sb.Append(first);
      }

      var hasPrefix = this.TryAssertString("0x") || this.TryAssertString("0X");
      var prefixOnlyLen = sb.Length;
      this.ReadWhileImpl_(ref sb, HEX_MATCHES);
      if (hasPrefix && sb.Length == prefixOnlyLen) {
        Asserts.Fail("Hex number contained '0x' prefix with no digits.");
      }

      return default(TParser).Parse(sb.AsSpan());
    } finally {
      sb.Dispose();
    }
  }
}