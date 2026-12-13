using System;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.util.asserts;


namespace schema.text.reader;

internal class SchemaTextReaderNumbersTests {
  [Test]
  public void TestReadBytesNull() {
    using var tr = new SchemaTextReader("0,, ,255");
    Asserts.Equal([0, null, null, 255],
                  tr.ReadBytesIncludingEmpty(
                      TextReaderConstants.COMMA_CHARS,
                      TextReaderConstants.NEWLINE_CHARS));
  }

  [Test]
  public void TestReadHexBytesNull() {
    using var tr = new SchemaTextReader("0x00,, ,0xff");
    Asserts.Equal([0, null, null, 255],
                  tr.ReadHexBytesIncludingEmpty(
                      TextReaderConstants.COMMA_CHARS,
                      TextReaderConstants.NEWLINE_CHARS));
  }

  [Test]
  [TestCase("", new byte[0])]
  [TestCase("\n0", new byte[0])]
  [TestCase("0", new byte[] { 0 })]
  [TestCase("0, 255", new byte[] { 0, 255 })]
  [TestCase("0, , 255", new byte[] { 0, 255 })]
  [TestCase("0, 255\n1", new byte[] { 0, 255 })]
  public void TestReadBytes(string inputText, byte[] expectedValues) {
    using var tr = new SchemaTextReader(inputText);
    Asserts.Equal(expectedValues,
                  tr.ReadBytes(TextReaderConstants.COMMA_CHARS,
                               TextReaderConstants.NEWLINE_CHARS));
  }

  [Test]
  [TestCase("", new byte[0])]
  [TestCase("\n0x00", new byte[0])]
  [TestCase("0x00, 0xff", new byte[] { 0, 255 })]
  [TestCase("0x00, 0xff\n0x01", new byte[] { 0, 255 })]
  public void TestReadHexBytes(string inputText, byte[] expectedValues) {
    using var tr = new SchemaTextReader(inputText);
    Asserts.Equal(expectedValues,
                  tr.ReadHexBytes(TextReaderConstants.COMMA_CHARS,
                                  TextReaderConstants.NEWLINE_CHARS));
  }

  [Test]
  [TestCase("", new float[0])]
  [TestCase("\n0", new float[0])]
  [TestCase("-.01, 0.01", new[] { -.01f, 0.01f })]
  public void TestReadSingles(string inputText, float[] expectedValues) {
    using var tr = new SchemaTextReader(inputText);
    Asserts.Equal(expectedValues,
                  tr.ReadSingles(TextReaderConstants.COMMA_CHARS,
                                 TextReaderConstants.NEWLINE_CHARS));
  }

  [Test]
  public void TestTokensWithTrailingWhitespaceAndStringSeparators() {
    using var tr = new SchemaTextReader("123 , 456 \n1.5 , 2.25 \n10->20 ");
    CollectionAssert.AreEqual(new[] { 123, 456 }, tr.ReadInt32s(",", "\n"));
    CollectionAssert.AreEqual(new[] { 1.5f, 2.25f }, tr.ReadSingles(",", "\n"));
    CollectionAssert.AreEqual(new[] { 10, 20 }, tr.ReadInt32s("->", "\n"));

    using var emptyTr = new SchemaTextReader("10->->20 ");
    CollectionAssert.AreEqual(
        new int?[] { 10, null, 20 },
        emptyTr.ReadInt32sIncludingEmpty("->", "\n"));
  }

  [Test]
  public void TestReadLargeMultiChunkSinglesArrayFromStream() {
    var sb = new StringBuilder();
    var expected = new float[2000];
    for (var i = 0; i < expected.Length; ++i) {
      expected[i] = i * 0.25f - 100.5f;
      if (i > 0) {
        sb.Append(", ");
      }
      sb.Append(expected[i].ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    sb.Append('\n');
    sb.Append("after");

    var bytes = Encoding.UTF8.GetBytes(sb.ToString());
    using var ms = new MemoryStream(bytes, writable: false);
    using var tr = new SchemaTextReader(ms);

    var actual = tr.ReadSingles(
        TextReaderConstants.COMMA_CHARS,
        TextReaderConstants.NEWLINE_CHARS);
    CollectionAssert.AreEqual(expected, actual);
    Assert.AreEqual("after", tr.ReadLine());
  }

  [Test]
  public void TestCharAndReadOnlySpanStringNumberOverloads() {
    using var trChar = new SchemaTextReader("10, 20\n30,,40\n5,6");
    CollectionAssert.AreEqual(new byte[] { 10, 20 }, trChar.ReadBytes(',', '\n'));
    CollectionAssert.AreEqual(new byte?[] { 30, null, 40 }, trChar.ReadBytesIncludingEmpty(',', '\n'));
    CollectionAssert.AreEqual(new int[] { 5, 6 }, trChar.ReadInt32s(',', '\n'));

    string[] seps = [",", ";"];
    string[] terms = ["\n", "|"];
    using var trSpan = new SchemaTextReader("1,2;3|4;;5");
    CollectionAssert.AreEqual(new int[] { 1, 2, 3 }, trSpan.ReadInt32s(seps, terms));
    CollectionAssert.AreEqual(new int?[] { 4, null, 5 }, trSpan.ReadInt32sIncludingEmpty(seps, terms));
  }
}