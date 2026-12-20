using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.util.asserts;


namespace schema.text.reader;

internal sealed class TextReaderSlice6Tests {
  [Test]
  public void TestLazyLineNumberAndIndexInLineOnMultiChunkUtf8AndBackwardSeeks() {
    var filler = new string('a', 8190);
    var text = $"{filler}\r\n\u4f60\u597d\tXY\n\tZ\nend";
    using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text), writable: false);
    using var tr = new SchemaTextReader(ms);

    // Jump straight past 8KB chunk boundary without ever querying LineNumber/IndexInLine first.
    Assert.AreEqual(filler, tr.ReadUpToAndPastTerminator("\r\n"));
    var line1Start = tr.Position;
    Assert.AreEqual('\u4f60', tr.ReadChar());
    Assert.AreEqual('\u597d', tr.ReadChar());
    Assert.AreEqual('\t', tr.ReadChar());
    Assert.AreEqual("XY", tr.ReadUpToAndPastTerminator('\n'));

    // First lazy query spans across 2 chunks (0 -> past 8192).
    Assert.AreEqual(2, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    // Incremental forward advance + query in current chunk.
    Assert.AreEqual('\t', tr.ReadChar());
    Assert.AreEqual('Z', tr.ReadChar());
    Assert.AreEqual(2, tr.LineNumber);
    Assert.AreEqual(5, tr.IndexInLine);

    // Backward seek invalidates cached line position and recomputes accurately.
    tr.Position = line1Start + 3; // after '\u4f60'
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(1, tr.IndexInLine);

    // AdvanceIfTrue rollback preserves accurate lazy position.
    tr.AdvanceIfTrue(r => {
      r.ReadUpToAndPastTerminator('\n');
      Assert.AreEqual(2, r.LineNumber);
      return false;
    });
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(1, tr.IndexInLine);
  }

  [Test]
  public void TestReadNumberAtEofAndHexContiguousFastPaths() {
    using var tr = new SchemaTextReader("42.5");
    Assert.AreEqual(42.5f, tr.ReadSingle());
    Assert.IsTrue(tr.Eof);

    using var hexTr = new SchemaTextReader("  0xFF  -0x1A +2b 7f");
    Assert.AreEqual(0xFF, hexTr.ReadHexUInt32());
    Assert.AreEqual(-0x1A, hexTr.ReadHexInt32());
    Assert.AreEqual(0x2B, hexTr.ReadHexSByte());
    Assert.AreEqual(0x7F, hexTr.ReadHexByte());
    Assert.IsTrue(hexTr.Eof);

    // Verify large signed negative hex (>19 digits) still falls back cleanly.
    using var longNegHex = new SchemaTextReader("-0x000000000000000000000010");
    Assert.AreEqual(-16L, longNegHex.ReadHexInt64());
  }

  [Test]
  public void TestTryAssertStringAndSpanTokenMethods() {
    var acrossChunk = new string('p', 8190) + "TOKEN1,TOKEN2;end";
    using var ms = new MemoryStream(Encoding.UTF8.GetBytes(acrossChunk), writable: false);
    using var tr = new SchemaTextReader(ms);

    Span<char> bigScratch = new char[9000];
    var longPrefix = tr.ReadUpToStartOfTerminatorSpan("TOKEN1".AsSpan().Length > 0 ? ',' : '\n', bigScratch);
    Assert.AreEqual(8196, longPrefix.Length);
    tr.AssertChar(',');

    Span<char> smallScratch = stackalloc char[16];
    Assert.IsFalse(tr.TryAssertString("NOPE"));
    Assert.IsTrue(tr.TryAssertString("TOKEN2"));
    tr.AssertString(";end".AsSpan());
    Assert.Throws<Asserts.AssertionException>(() => tr.AssertString("missing"));

    using var wordTr = new SchemaTextReader("  alpha\tbeta,gamma ");
    Assert.AreEqual("alpha", wordTr.ReadWordSpan(smallScratch).ToString());
    Assert.AreEqual("beta", wordTr.ReadWordSpan(smallScratch).ToString());
    wordTr.AssertChar(',');
    Assert.IsFalse(wordTr.TryReadWord(new char[2], out _));
    Assert.IsTrue(wordTr.TryReadWord(smallScratch, out var written));
    Assert.AreEqual("gamma", smallScratch[..written].ToString());
  }

  [Test]
  public void TestSplitSpanAndReadStringsAndSkipToEndOfLine() {
    var parts = new List<string>();
    foreach (var slice in SchemaTextReader.SplitSpan("a,,b,c".AsSpan(), ',')) {
      parts.Add(slice.ToString());
    }
    CollectionAssert.AreEqual(new[] { "a", "", "b", "c" }, parts);

    using var sTr = new SchemaTextReader("x::y::\nz|w;tail\rabc\ndef");
    CollectionAssert.AreEqual(new[] { "x", "y", "" }, sTr.ReadStrings("::", "\n"));
    CollectionAssert.AreEqual(new[] { "z", "w" }, sTr.ReadStrings([',', '|'], [';', '\n']));
    sTr.SkipToEndOfLine(); // consumes "tail\r", leaving "abc\ndef"
    Assert.AreEqual("abc", sTr.ReadLine());
    Assert.AreEqual("def", sTr.ReadRemainder());
  }

  [Test]
  public void TestVariableByteEncodingFullSliceDecodeAcrossBufferBoundary() {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    var shiftJis = Encoding.GetEncoding(932);
    var text = new string('a', 8191) + "あいうえお";
    using var ms = new MemoryStream(shiftJis.GetBytes(text), writable: false);
    using var tr = new SchemaTextReader(ms, shiftJis);

    Assert.AreEqual(new string('a', 8191), tr.ReadString(8191));
    Assert.AreEqual("あいうえお", tr.ReadRemainder());

    using var utf8Ms = new MemoryStream(Encoding.UTF8.GetBytes("a\u4f60\U0001F600"), writable: false);
    using var utf8Tr = new SchemaTextReader(utf8Ms);
    Assert.AreEqual("a\u4f60\U0001F600", utf8Tr.ReadRemainder());
  }
}

