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

  [Test]
  public void TestAllNumericTypesAndOverloads() {
    ReadOnlySpan<string> sSeps = [","];
    ReadOnlySpan<string> sTerms = ["\n"];

    var lines = string.Join(
        '\n',
        "-5, 12",
        "-0x05, 0x0C",
        "-1000, 1000",
        "-0x0100, 0x0100",
        "100, 65000",
        "0x0064, 0xFDE8",
        "0x00000010, -0x00000010",
        "1, 4000000000",
        "0x00000001, 0xEE6B2800",
        "-9000000000000, 9000000000000",
        "-0x1000000000, 0x1000000000",
        "1, 18000000000000000000",
        "0x1, 0xF9CA5A1351740000",
        "-1.25, 2.5");

    using var tr = new SchemaTextReader(lines);
    CollectionAssert.AreEqual(new sbyte[] { -5, 12 }, tr.ReadSBytes(sSeps, sTerms));
    CollectionAssert.AreEqual(new sbyte[] { -5, 12 }, tr.ReadHexSBytes(sSeps, sTerms));
    CollectionAssert.AreEqual(new short[] { -1000, 1000 }, tr.ReadInt16s(sSeps, sTerms));
    CollectionAssert.AreEqual(new short[] { -256, 256 }, tr.ReadHexInt16s(sSeps, sTerms));
    CollectionAssert.AreEqual(new ushort[] { 100, 65000 }, tr.ReadUInt16s(sSeps, sTerms));
    CollectionAssert.AreEqual(new ushort[] { 100, 65000 }, tr.ReadHexUInt16s(sSeps, sTerms));
    CollectionAssert.AreEqual(new int[] { 16, -16 }, tr.ReadHexInt32s(sSeps, sTerms));
    CollectionAssert.AreEqual(new uint[] { 1u, 4000000000u }, tr.ReadUInt32s(sSeps, sTerms));
    CollectionAssert.AreEqual(new uint[] { 1u, 4000000000u }, tr.ReadHexUInt32s(sSeps, sTerms));
    CollectionAssert.AreEqual(new long[] { -9000000000000L, 9000000000000L }, tr.ReadInt64s(sSeps, sTerms));
    CollectionAssert.AreEqual(new long[] { -0x1000000000L, 0x1000000000L }, tr.ReadHexInt64s(sSeps, sTerms));
    CollectionAssert.AreEqual(new ulong[] { 1UL, 18000000000000000000UL }, tr.ReadUInt64s(sSeps, sTerms));
    CollectionAssert.AreEqual(new ulong[] { 1UL, 0xF9CA5A1351740000UL }, tr.ReadHexUInt64s(sSeps, sTerms));
    CollectionAssert.AreEqual(new[] { -1.25d, 2.5d }, tr.ReadDoubles(sSeps, sTerms));

    var emptyLines = string.Join(
        '\n',
        "-1,,2",
        "-0x1,,0x2",
        "-10,,20",
        "10,,20",
        "1,,2",
        "-1000000000000,,1000000000000",
        "1,,18000000000000000000",
        "-1.5,,1.5");
    using var trE = new SchemaTextReader(emptyLines);
    CollectionAssert.AreEqual(new sbyte?[] { -1, null, 2 }, trE.ReadSBytesIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new sbyte?[] { -1, null, 2 }, trE.ReadHexSBytesIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new short?[] { -10, null, 20 }, trE.ReadInt16sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new ushort?[] { 10, null, 20 }, trE.ReadUInt16sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new uint?[] { 1u, null, 2u }, trE.ReadUInt32sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new long?[] { -1000000000000L, null, 1000000000000L }, trE.ReadInt64sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new ulong?[] { 1UL, null, 18000000000000000000UL }, trE.ReadUInt64sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new double?[] { -1.5d, null, 1.5d }, trE.ReadDoublesIncludingEmpty(sSeps, sTerms));

    var hexEmptyLines = string.Join(
        '\n',
        "-0x1,,0x2",
        "0xA,,0xB",
        "-0x100,,0x100",
        "0x100,,0x200",
        "-0x1000000000,,0x1000000000",
        "0x1,,0xFEDCBA9876543210",
        "-1.5,,2.25");
    using var trHexE = new SchemaTextReader(hexEmptyLines);
    CollectionAssert.AreEqual(new short?[] { -1, null, 2 }, trHexE.ReadHexInt16sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new ushort?[] { 10, null, 11 }, trHexE.ReadHexUInt16sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new int?[] { -0x100, null, 0x100 }, trHexE.ReadHexInt32sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new uint?[] { 0x100u, null, 0x200u }, trHexE.ReadHexUInt32sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new long?[] { -0x1000000000L, null, 0x1000000000L }, trHexE.ReadHexInt64sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new ulong?[] { 1UL, null, 0xFEDCBA9876543210UL }, trHexE.ReadHexUInt64sIncludingEmpty(sSeps, sTerms));
    CollectionAssert.AreEqual(new float?[] { -1.5f, null, 2.25f }, trHexE.ReadSinglesIncludingEmpty(sSeps, sTerms));
  }
}