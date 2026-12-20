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
  public void TestUnbufferedStreamReaderSingleByteAndMultiByte() {
    var latin1 = Encoding.GetEncoding(28591);
    using var ms1 = new MemoryStream(latin1.GetBytes("abc\xE9"));
    using var r1 = new UnbufferedStreamReader(ms1, latin1);
    Assert.That(r1.TryReadChar(out var c0), Is.True);
    Assert.That(c0, Is.EqualTo('a'));
    Span<char> buf = stackalloc char[3];
    Assert.That(r1.ReadChars(buf), Is.EqualTo(3));
    Assert.That(buf.ToString(), Is.EqualTo("bc\u00E9"));
    Assert.That(r1.TryReadChar(out _), Is.False);

    using var ms2 = new MemoryStream(Encoding.UTF8.GetBytes("hi🚀!"));
    using var r2 = new UnbufferedStreamReader(ms2, Encoding.UTF8);
    Assert.That(r2.ReadChar(), Is.EqualTo('h'));
    Assert.That(r2.ReadChar(), Is.EqualTo('i'));
    Span<char> surrogate = stackalloc char[2];
    surrogate[0] = r2.ReadChar();
    surrogate[1] = r2.ReadChar();
    Assert.That(new string(surrogate), Is.EqualTo("🚀"));
    Assert.That(r2.ReadChar(), Is.EqualTo('!'));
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
}

