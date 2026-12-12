using System;
using System.Linq;

using schema.util.asserts;
using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public void AssertByte(byte expectedValue)
    => Asserts.Equal(expectedValue, this.ReadByte());

  public byte ReadByte()
    => this.ReadNumberWithMatches_(
        POSITIVE_INTEGER_MATCHES_,
        this.ConvertByte_);


  public void AssertSByte(sbyte expectedValue)
    => Asserts.Equal(expectedValue, this.ReadSByte());

  public sbyte ReadSByte()
    => this.ReadNumberWithMatches_(
        NEGATIVE_INTEGER_MATCHES_,
        this.ConvertSByte_);


  public void AssertInt16(short expectedValue)
    => Asserts.Equal(expectedValue, this.ReadInt16());

  public short ReadInt16()
    => this.ReadNumberWithMatches_(
        NEGATIVE_INTEGER_MATCHES_,
        this.ConvertInt16_);

  public void AssertUInt16(ushort expectedValue)
    => Asserts.Equal(expectedValue, this.ReadUInt16());


  public ushort ReadUInt16()
    => this.ReadNumberWithMatches_(
        POSITIVE_INTEGER_MATCHES_,
        this.ConvertUInt16_);


  public void AssertInt32(int expectedValue)
    => Asserts.Equal(expectedValue, this.ReadInt32());

  public int ReadInt32()
    => this.ReadNumberWithMatches_(
        NEGATIVE_INTEGER_MATCHES_,
        this.ConvertInt32_);


  public void AssertUInt32(uint expectedValue)
    => Asserts.Equal(expectedValue, this.ReadUInt32());

  public uint ReadUInt32()
    => this.ReadNumberWithMatches_(
        POSITIVE_INTEGER_MATCHES_,
        this.ConvertUInt32_);


  public void AssertInt64(long expectedValue)
    => Asserts.Equal(expectedValue, this.ReadInt64());

  public long ReadInt64()
    => this.ReadNumberWithMatches_(
        NEGATIVE_INTEGER_MATCHES_,
        this.ConvertInt64_);


  public void AssertUInt64(ulong expectedValue)
    => Asserts.Equal(expectedValue, this.ReadUInt64());

  public ulong ReadUInt64()
    => this.ReadNumberWithMatches_(
        POSITIVE_INTEGER_MATCHES_,
        this.ConvertUInt64_);


  public void AssertSingle(float expectedValue)
    => Asserts.Equal(expectedValue, this.ReadSingle());

  public float ReadSingle()
    => this.ReadNumberWithMatches_(FLOAT_MATCHES_, this.ConvertSingle_);


  public void AssertDouble(double expectedValue)
    => Asserts.Equal(expectedValue, this.ReadDouble());

  public double ReadDouble()
    => this.ReadNumberWithMatches_(FLOAT_MATCHES_, this.ConvertDouble_);

  private T ReadNumberWithMatches_<T>(
      ReadOnlySpan<char> matches,
      ConvertSpanToValue<T> converter) {
    var sb = new ValueStringBuilder(stackalloc char[64]);
    try {
      this.ReadMatchingNonWhitespaceChars_(ref sb, matches);
      return converter(sb.AsSpan());
    } finally {
      sb.Dispose();
    }
  }

  private static readonly char[] DIGIT_MATCHES_ = [
      '0', '1', '2', '3', '4', '5', '6', '7', '8', '9'
  ];

  private static readonly char[] POSITIVE_INTEGER_MATCHES_ =
      DIGIT_MATCHES_;

  private static readonly char[] NEGATIVE_INTEGER_MATCHES_ =
      POSITIVE_INTEGER_MATCHES_.Concat(['-']).ToArray();


  private static readonly char[] FLOAT_MATCHES_ =
      NEGATIVE_INTEGER_MATCHES_.Concat(['.', 'e', 'E', '+']).ToArray();

  private void ReadPositiveIntegerChars_(ref ValueStringBuilder sb)
    => this.ReadMatchingNonWhitespaceChars_(
        ref sb,
        POSITIVE_INTEGER_MATCHES_);

  private void ReadNegativeIntegerChars_(ref ValueStringBuilder sb)
    => this.ReadMatchingNonWhitespaceChars_(
        ref sb,
        NEGATIVE_INTEGER_MATCHES_);

  private void ReadFloatChars_(ref ValueStringBuilder sb)
    => this.ReadMatchingNonWhitespaceChars_(
        ref sb,
        FLOAT_MATCHES_);

  private void ReadMatchingNonWhitespaceChars_(
      ref ValueStringBuilder sb,
      ReadOnlySpan<char> matches) {
    this.SkipManyIfPresent(TextReaderConstants.TERMINATORS);
    this.ReadWhileImpl_(ref sb, matches);
    this.SkipManyIfPresent(TextReaderConstants.TERMINATORS);
  }
}