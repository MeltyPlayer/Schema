using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;


namespace schema.binary;

internal class StringWriterTests {
  [Test]
  public async Task TestWriteStringWithExactLengthMultibytePaddingAndTruncation() {
    var bw = new SchemaBinaryWriter();
    // "你好世界" is 12 UTF-8 bytes; truncating to 10 bytes fits 3 chars (9 bytes) + 1 null byte.
    bw.WriteStringWithExactLength(StringEncodingType.Utf8, "你好世界", 10);
    // "Hi" is 4 UTF-16 LE bytes; padded to 8 bytes with 4 zero bytes.
    bw.WriteStringWithExactLength(StringEncodingType.Utf16, "Hi", 8);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(18, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual("你好世", br.ReadString(StringEncodingType.Utf8, 10));
    Assert.AreEqual("Hi", br.ReadString(StringEncodingType.Utf16, 8));
  }

  [Test]
  public async Task TestLargeStringsAvoidStackOverflow() {
    var largeAscii = new string('A', 2048);
    var largeUtf8 = new string('你', 600); // 1800 UTF-8 bytes

    var bw = new SchemaBinaryWriter();
    bw.WriteString(StringEncodingType.Ascii, largeAscii);
    bw.WriteStringWithExactLength(StringEncodingType.Utf8, largeUtf8, 2048);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(2048 + 2048, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(largeAscii, br.ReadString(2048));
    Assert.AreEqual(largeUtf8, br.ReadString(StringEncodingType.Utf8, 2048));
  }

  [Test]
  public async Task TestWriteStringWithExactLengthSmallerThanFirstScalarAndUtf32Be() {
    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    bw.WriteStringWithExactLength(StringEncodingType.Utf8, "😀", 1);
    bw.WriteStringNT(StringEncodingType.Utf32, "hi");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(0, bytes[0]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), Endianness.BigEndian);
    br.AssertByte(0);
    Assert.AreEqual("hi", br.ReadStringNT(StringEncodingType.Utf32));
  }
}

