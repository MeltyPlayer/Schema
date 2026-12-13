using System.IO;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;


namespace schema.binary;

internal class StringWriterTests {
  [Test]
  public async Task TestWriteStringWithExactLengthMultibytePaddingAndTruncation() {
    var bw = new SchemaBinaryWriter();
    // "你好世界" has 4 chars; truncating to 3 chars writes "你好世" (9 UTF-8 bytes).
    bw.WriteStringWithExactCharCount(StringEncodingType.Utf8, "你好世界", 3);
    // "Hi" has 2 chars; padded to 8 UTF-16 LE chars with 6 NUL chars (16 bytes).
    bw.WriteStringWithExactCharCount(StringEncodingType.Utf16, "Hi", 8);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(25, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual("你好世", br.ReadString(StringEncodingType.Utf8, 3));
    Assert.AreEqual("Hi", br.ReadString(StringEncodingType.Utf16, 8));
  }

  [Test]
  public async Task TestLargeStringsAvoidStackOverflow() {
    var largeAscii = new string('A', 2048);
    var largeUtf8 = new string('你', 600); // 1800 UTF-8 bytes

    var bw = new SchemaBinaryWriter();
    bw.WriteString(StringEncodingType.Ascii, largeAscii);
    bw.WriteStringWithExactCharCount(StringEncodingType.Utf8, largeUtf8, 2048);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(2048 + 600 * 3 + 1448, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(largeAscii, br.ReadString(2048));
    Assert.AreEqual(largeUtf8, br.ReadString(StringEncodingType.Utf8, 2048));
  }

  [Test]
  public async Task TestWriteStringWithExactLengthSmallerThanFirstScalarAndUtf32Be() {
    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    bw.WriteStringWithExactCharCount(StringEncodingType.Utf8, "😀", 1);
    bw.WriteNullTerminatedString(StringEncodingType.Utf32, "hi");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(0, bytes[0]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), Endianness.BigEndian);
    br.AssertByte(0);
    Assert.AreEqual("hi", br.ReadNullTerminatedString(StringEncodingType.Utf32));
  }

  [Test]
  public async Task TestWriteStringWithExactLengthSurrogateReplacementPadding() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteStringWithExactCharCount(Encoding.ASCII, "A😀", 4);
    bw.WriteByte(0x7F);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(
        new byte[] { (byte) 'A', (byte) '?', (byte) '?', 0, 0x7F },
        bytes);

    using var br = new SchemaBinaryReader(bytes);
    Assert.AreEqual("A??", br.ReadString(Encoding.ASCII, 4));
    Assert.AreEqual(0x7F, br.ReadByte());
  }
}

