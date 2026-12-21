using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class EncodingTests {
  [BinarySchema]
  public partial class AsciiWrapper : IBinaryConvertible {
    [StringEncoding(TextEncoding.Ascii)]
    [NullTerminated]
    public string Text { get; set; }
  }

  [Test]
  [TestCase("")]
  [TestCase("Foo bar")]
  [TestCase("Hello world!")]
  [TestCase("Multiple\nLines")]
  public async Task TestAscii(string text) {
    var asciiWrapper = new AsciiWrapper { Text = text };
    await BinarySchemaAssert.WritesAndReadsIdentically(asciiWrapper);
  }


  [BinarySchema]
  public partial class Utf8Wrapper : IBinaryConvertible {
    [StringEncoding(TextEncoding.Utf8)]
    [NullTerminated]
    public string Text { get; set; }
  }

  [Test]
  [TestCase("")]
  [TestCase("Foo bar")]
  [TestCase("Hello world!")]
  [TestCase("Multiple\nLines")]
  [TestCase("你好世界")]
  public async Task TestUtf8(string text) {
    var utf8Wrapper = new Utf8Wrapper { Text = text };
    await BinarySchemaAssert.WritesAndReadsIdentically(utf8Wrapper);
  }


  [BinarySchema]
  public partial class Utf16Wrapper : IBinaryConvertible {
    [StringEncoding(TextEncoding.Utf16)]
    [NullTerminated]
    public string Text { get; set; }
  }

  [Test]
  [TestCase("", Endianness.LittleEndian)]
  [TestCase("", Endianness.BigEndian)]
  [TestCase("Foo bar", Endianness.LittleEndian)]
  [TestCase("Foo bar", Endianness.BigEndian)]
  [TestCase("Hello world!", Endianness.LittleEndian)]
  [TestCase("Hello world!", Endianness.BigEndian)]
  [TestCase("Multiple\nLines", Endianness.LittleEndian)]
  [TestCase("Multiple\nLines", Endianness.BigEndian)]
  [TestCase("你好世界", Endianness.LittleEndian)]
  [TestCase("你好世界", Endianness.BigEndian)]
  public async Task TestUtf16(string text, Endianness endianness) {
    var utf16Wrapper = new Utf16Wrapper { Text = text };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        utf16Wrapper,
        endianness);
  }


  [BinarySchema]
  public partial class Utf32Wrapper : IBinaryConvertible {
    [StringEncoding(TextEncoding.Utf32)]
    [NullTerminated]
    public string Text { get; set; }
  }

  [Test]
  [TestCase("")]
  [TestCase("Foo bar")]
  [TestCase("Hello world!")]
  [TestCase("Multiple\nLines")]
  [TestCase("你好世界")]
  public async Task TestUtf32(string text) {
    var utf32Wrapper = new Utf32Wrapper { Text = text };
    await BinarySchemaAssert.WritesAndReadsIdentically(utf32Wrapper);
  }

  [BinarySchema]
  public partial class MultibyteStringsWrapper : IBinaryConvertible {
    [CharCount(IntegerType.Byte)]
    [StringEncoding(TextEncoding.Utf8)]
    public string Utf8Immediate { get; set; }

    [CharCount(12)]
    [StringEncoding(TextEncoding.Utf16)]
    public string Utf16Fixed { get; set; }

    [WCharCountOf(nameof(DynamicUtf8))]
    private byte len_;

    [RCharCount(nameof(len_))]
    [StringEncoding(TextEncoding.Utf8)]
    public string DynamicUtf8 { get; set; }
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestMultibyteStringsRoundTrip(Endianness endianness) {
    var input = new MultibyteStringsWrapper {
        Utf8Immediate = "你好世界!",
        Utf16Fixed = "Abc你",
        DynamicUtf8 = "テスト",
    };

    var bw = new SchemaBinaryWriter(endianness);
    input.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), endianness);
    var output = br.ReadNew<MultibyteStringsWrapper>();

    Assert.AreEqual(input.Utf8Immediate, output.Utf8Immediate);
    Assert.AreEqual(input.Utf16Fixed, output.Utf16Fixed);
    Assert.AreEqual(input.DynamicUtf8, output.DynamicUtf8);
  }

  [BinarySchema]
  public partial class ShiftJisFixedCharWrapper : IBinaryConvertible {
    [CharCount(10)]
    [StringEncoding(TextEncoding.ShiftJis)]
    public string Field { get; set; } = "";
  }

  [Test]
  [TestCase("テスト123")]
  [TestCase("ASCII")]
  public async Task TestShiftJisFixedCharCountRoundTrip(string value)
    => await BinarySchemaAssert.WritesAndReadsIdentically(
        new ShiftJisFixedCharWrapper { Field = value });
}