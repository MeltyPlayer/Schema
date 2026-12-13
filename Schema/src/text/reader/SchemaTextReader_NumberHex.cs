using System;

using schema.util.asserts;
using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public void AssertHexByte(byte expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexByte());

  public byte ReadHexByte()
    => this.ReadHexNumberWith_(this.ConvertHexByte_, allowSign: false);


  public void AssertHexSByte(sbyte expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexSByte());

  public sbyte ReadHexSByte()
    => this.ReadHexNumberWith_(this.ConvertHexSByte_, allowSign: true);


  public void AssertHexInt16(short expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexInt16());

  public short ReadHexInt16()
    => this.ReadHexNumberWith_(this.ConvertHexInt16_, allowSign: true);

  public void AssertHexUInt16(ushort expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexUInt16());

  public ushort ReadHexUInt16()
    => this.ReadHexNumberWith_(this.ConvertHexUInt16_, allowSign: false);


  public void AssertHexInt32(int expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexInt32());

  public int ReadHexInt32()
    => this.ReadHexNumberWith_(this.ConvertHexInt32_, allowSign: true);


  public void AssertHexUInt32(uint expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexUInt32());

  public uint ReadHexUInt32()
    => this.ReadHexNumberWith_(this.ConvertHexUInt32_, allowSign: false);


  public void AssertHexInt64(long expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexInt64());

  public long ReadHexInt64()
    => this.ReadHexNumberWith_(this.ConvertHexInt64_, allowSign: true);


  public void AssertHexUInt64(ulong expectedValue)
    => Asserts.Equal(expectedValue, this.ReadHexUInt64());

  public ulong ReadHexUInt64()
    => this.ReadHexNumberWith_(this.ConvertHexUInt64_, allowSign: false);


  private static readonly string[] HEX_SPECIFIER_MATCHES_ = ["0x", "0X"];

  private static readonly char[] HEX_MATCHES = [
      '0', '1', '2', '3', '4', '5', '6', '7', '8', '9',
      'a', 'b', 'c', 'd', 'e', 'f',
      'A', 'B', 'C', 'D', 'E', 'F',
  ];

  private T ReadHexNumberWith_<T>(
      ConvertSpanToValue<T> converter,
      bool allowSign) {
    this.SkipManyIfPresent(TextReaderConstants.WHITESPACE_CHARS);
    var sb = new ValueStringBuilder(stackalloc char[32]);
    try {
      if (allowSign && this.impl_.TryPeekChar(out var first) && first is '-' or '+') {
        this.ReadChar();
        sb.Append(first);
      }

      this.SkipOnceIfPresent(HEX_SPECIFIER_MATCHES_);
      this.ReadWhileImpl_(ref sb, HEX_MATCHES);
      return converter(sb.AsSpan());
    } finally {
      sb.Dispose();
    }
  }
}