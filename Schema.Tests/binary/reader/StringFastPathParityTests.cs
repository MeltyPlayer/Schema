using System;
using System.IO;
using System.Linq;
using System.Text;

using NUnit.Framework;

using schema.text.reader;
using schema.util.streams;
using schema.util.strings;

namespace schema.binary;

internal sealed class StringFastPathParityTests {
  [Test]
  public void TestReadStringWithExactByteCountPaddingAndMultiByteGuards() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteStringWithExactByteCount("hi   ", 5);
    bw.WriteStringWithExactByteCount(TextEncoding.Utf8, "café  ", 8, ' ');
    // UTF-16LE "ab" padded with '@' -> 0x40 0x00 (must NOT trim raw single 0x40 byte!).
    bw.WriteBytes(Encoding.Unicode.GetBytes("ab@"));
    // Shift-JIS character whose second byte is 0x40 ('@'): ソ = 0x83 0x5C, 〒 = ... let's test 0x82 0x40 (fullwidth space / Kanji)
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    var sjis = Encoding.GetEncoding(932);
    bw.WriteBytes(sjis.GetBytes("\u3000@@"));

    var bytes = bw.ToArray();
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.That(br.ReadStringWithExactByteCount(5, ' ', trimPadding: true), Is.EqualTo("hi"));
    Assert.That(br.ReadStringWithExactByteCount(TextEncoding.Utf8, 8, ' ', trimPadding: true), Is.EqualTo("café"));
    Assert.That(br.ReadStringWithExactByteCount(Encoding.Unicode, 6, '@', trimPadding: true), Is.EqualTo("ab"));
    Assert.That(br.ReadStringWithExactByteCount(sjis, 4, '@', trimPadding: true), Is.EqualTo("\u3000"));
  }

  [Test]
  public void TestAssertNullTerminatedStringAsciiAndFallback() {
    var payload = "hello_ascii\0non_ascii_"u8.ToArray()
                                              .Concat(new byte[] { 0xFF, 0 })
                                              .Concat("wrong\0"u8.ToArray())
                                              .ToArray();
    using var br = new SchemaBinaryReader(payload);
    br.AssertNullTerminatedString("hello_ascii");
    br.AssertNullTerminatedString("non_ascii_?");
    Assert.That(
        () => br.AssertNullTerminatedString("other"),
        Throws.Exception);
  }

  [Test]
  public void TestStringExtensionsVectorizedSplitsAndIndexOfFirst() {
    Assert.That("abcdef".IndexOfFirst(['x', 'd', 'b'], 0), Is.EqualTo(1));
    Assert.That("abcdef".IndexOfFirst(['x', 'd', 'b'], 2), Is.EqualTo(3));
    Assert.That("abcdef".IndexOfFirst(['x', 'z'], 0), Is.EqualTo(-1));

    CollectionAssert.AreEqual(
        new[] { "a", "b", "c" },
        "a,,b,c,".SplitViaChar(',', includeEmpty: false).ToArray());
    CollectionAssert.AreEqual(
        new[] { "a", "", "b", "c", "" },
        "a,,b,c,".SplitViaChar(',', includeEmpty: true).ToArray());
    CollectionAssert.AreEqual(
        new[] { "a", "b", "c" },
        "a::b::c".SplitViaString(":", includeEmpty: false).ToArray());
    CollectionAssert.AreEqual(
        new[] { "a", "b", "c" },
        "a--b----c--".SplitViaString("--", includeEmpty: false).ToArray());
    CollectionAssert.AreEqual(
        new[] { "a", "b", "", "c", "" },
        "a--b----c--".SplitViaString("--", includeEmpty: true).ToArray());
  }

  [Test]
  public void TestTextReaderSingleCharStringDelimiterDispatch() {
    using var tr = new SchemaTextReader("1.5 2.5  -3.25\nnext");
    var singles = tr.ReadSingles(" ", "\n");
    CollectionAssert.AreEqual(new[] { 1.5f, 2.5f, -3.25f }, singles);
    Assert.That(tr.ReadWord(), Is.EqualTo("next"));
  }

  [Test]
  public void TestLatin1ExtendedPadCharTrimAndSpanElementReverserGuards() {
    using var bw = new SchemaBinaryWriter();
    bw.WriteStringWithExactByteCount(TextEncoding.Latin1, "hi", 6, '\u00FF');
    using var br = new SchemaBinaryReader(bw.ToArray());
    Assert.That(
        br.ReadStringWithExactByteCount(TextEncoding.Latin1, 6, '\u00FF', trimPadding: true),
        Is.EqualTo("hi"));

    var reverser = new SpanElementReverser();
    byte[] threeBytes = [1, 2, 3];
    Assert.Throws<ArgumentOutOfRangeException>(() => reverser.ReverseElements(threeBytes, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => reverser.ReverseElements(threeBytes, 2));
  }

  [Test]
  public void TestZeroAllocSpanAssertsSlowWindowAndSpanWriterOverloads() {
    Span<byte> buf = stackalloc byte[128];
    var sw = new SchemaSpanWriter(buf, Endianness.BigEndian);
    sw.WriteStringWithExactByteCount("hi", 4, '\0');
    sw.WriteStringWithExactByteCount(TextEncoding.Utf8, "ab".AsSpan(), 4, '_');
    sw.WriteStringWithExactByteCount(TextEncoding.Utf16, "XY", 6, '\0');
    sw.WriteStringWithExactByteCount(Encoding.BigEndianUnicode, "Z".AsSpan(), 4, '!');

    using (var bw = new SchemaBinaryWriter(Endianness.LittleEndian)) {
      bw.WriteBytes(buf.Slice(0, sw.BytesWritten));
      bw.WriteNullTerminatedString(TextEncoding.Utf16, "slow_utf16");
      bw.WriteNullTerminatedString(TextEncoding.Utf32, "utf32");
      bw.WriteNullTerminatedString(TextEncoding.Windows1252, "\u20AC\u00E9");

      var data = bw.ToArray();
      using var brSpan = new SchemaBinaryReader(data, Endianness.BigEndian);
      IBinaryReader ifaceBr = brSpan;
      ifaceBr.AssertStringWithExactByteCount(4, "hi\0\0".AsSpan(), '\0', trimPadding: false);
      ifaceBr.AssertStringWithExactByteCount(TextEncoding.Utf8, 4, "ab__".AsSpan(), '\0', trimPadding: false);
      ifaceBr.AssertStringWithExactByteCount(TextEncoding.Utf16, 6, "XY".AsSpan());
      ifaceBr.AssertStringWithExactByteCount(Encoding.BigEndianUnicode, 4, "Z".AsSpan(), '!');

      ifaceBr.PushContainerEndianness(Endianness.LittleEndian);
      ifaceBr.AssertNullTerminatedString(TextEncoding.Utf16, "slow_utf16".AsSpan());
      ifaceBr.AssertNullTerminatedString(TextEncoding.Utf32, "utf32".AsSpan());
      ifaceBr.AssertNullTerminatedString(TextEncoding.Windows1252, "\u20AC\u00E9".AsSpan());

      // Exercise the non-array-backed MemoryStream slow fallback (> window buffer)
      var longText = new string('Q', 300);
      using var longBw = new SchemaBinaryWriter(Endianness.BigEndian);
      longBw.WriteNullTerminatedString(TextEncoding.Utf16, longText);
      longBw.WriteNullTerminatedString(TextEncoding.Utf32, "W");
      longBw.WriteNullTerminatedString(TextEncoding.Utf8, longText);

      using var msBr = new SchemaBinaryReader(new MemoryStream(longBw.ToArray()), Endianness.BigEndian);
      msBr.AssertNullTerminatedString(TextEncoding.Utf16, longText.AsSpan());
      msBr.AssertNullTerminatedString(TextEncoding.Utf32, "W".AsSpan());
      msBr.AssertNullTerminatedString(TextEncoding.Utf8, longText.AsSpan());
    }
  }
}

