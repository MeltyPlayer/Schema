using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

  [Test]
  public void TestTabWidthValidationNegativeReadsEmptyCommentPrefixAndStreamReset() {
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SchemaTextReader("abc", 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SchemaTextReader("abc", -2));
    using var ms = new MemoryStream("abc"u8.ToArray());
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SchemaTextReader(ms, 0));

    using var nonSeekable = new ShortReadStream([1, 2, 3], canSeek: false);
    Assert.Throws<ArgumentException>(() => _ = new SchemaTextReader(nonSeekable));

    using var tr = new SchemaTextReader("abc");
    Assert.Throws<ArgumentOutOfRangeException>(() => tr.Reset("def", 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => tr.Reset(ms, null, -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => tr.ReadString(-1));
    Assert.Throws<ArgumentOutOfRangeException>(() => tr.ReadChars(-1));

    // Dispose followed by Reset on another source must work cleanly
    tr.Dispose();
    tr.Reset("10 20");
    Assert.AreEqual(10, tr.ReadInt32());

    // Empty / null lineCommentPrefix must not infinite-loop
    using var commentTr = new SchemaTextReader("   /*c*/  ok");
    commentTr.SkipCommentsAndWhitespace(string.Empty);
    Assert.AreEqual("ok", commentTr.ReadRemainder());

    using var eofCommentTr = new SchemaTextReader("   ");
    eofCommentTr.SkipCommentsAndWhitespace(string.Empty);
    Assert.IsTrue(eofCommentTr.Eof);
    eofCommentTr.SkipCommentsAndWhitespace(null!);
    Assert.IsTrue(eofCommentTr.Eof);
  }

  [Test]
  public void TestBomShortReadsPlusSignHexBarePrefixAndChunkBoundaryTerminatorPriority() {
    // 1-byte chunked BOM detection (non-Latin1 char verifies UTF-8 BOM won over Latin1 fallback)
    var payload = "hi\u4f60"u8.ToArray();
    var utf8Bom = new byte[3 + payload.Length];
    utf8Bom[0] = 0xEF;
    utf8Bom[1] = 0xBB;
    utf8Bom[2] = 0xBF;
    payload.CopyTo(utf8Bom, 3);
    using var bomStream = new ShortReadStream(utf8Bom, maxBytesPerRead: 1);
    using var bomTr = new SchemaTextReader(bomStream, Encoding.Latin1);
    Assert.AreEqual("hi\u4f60", bomTr.ReadRemainder());

    // +42 consistency across signed decimal parsers
    using var plusTr = new SchemaTextReader("+42 +1000 +123456 +9876543210");
    Assert.AreEqual((sbyte) 42, plusTr.ReadSByte());
    Assert.AreEqual((short) 1000, plusTr.ReadInt16());
    Assert.AreEqual(123456, plusTr.ReadInt32());
    Assert.AreEqual(9876543210L, plusTr.ReadInt64());

    // Bare 0x / -0x must fail cleanly (both scalar & split array readers)
    using var bareHex1 = new SchemaTextReader("0x");
    Assert.Throws<Asserts.AssertionException>(() => _ = bareHex1.ReadHexUInt32());
    using var bareHex2 = new SchemaTextReader("-0x");
    Assert.Throws<Asserts.AssertionException>(() => _ = bareHex2.ReadHexInt32());
    using var bareHexArr1 = new SchemaTextReader("0x, 0xFF");
    Assert.Throws<Asserts.AssertionException>(() => _ = bareHexArr1.ReadHexBytes(",", "\n"));
    using var bareHexArr2 = new SchemaTextReader("0x, 0xFF");
    Assert.Throws<Asserts.AssertionException>(() => _ = bareHexArr2.ReadHexInt32sIncludingEmpty(",", "\n"));

    // Also test ReadRemainder across a large >8192 char UTF-8 stream (multi-chunk refill)
    var largeRemainder = new string('x', 8200) + "tail\u4f60";
    using var largeStream = new MemoryStream(Encoding.UTF8.GetBytes(largeRemainder), writable: false);
    using var largeTr = new SchemaTextReader(largeStream);
    Assert.AreEqual(largeRemainder, largeTr.ReadRemainder());

    // Overlapping terminator priority ["AB", "A"] across 8192-char chunk boundary:
    // "AB" is listed first and must win even though 'A' alone sits at index 8191.
    var boundaryText = new string('x', 8191) + "ABafter";
    using var boundaryStream = new MemoryStream(Encoding.UTF8.GetBytes(boundaryText), writable: false);
    using var boundaryTr = new SchemaTextReader(boundaryStream);
    var prefix = boundaryTr.ReadUpToAndPastTerminator(new[] { "AB", "A" });
    Assert.AreEqual(8191, prefix.Length);
    Assert.AreEqual("after", boundaryTr.ReadRemainder());

    // UTF-16 BE, UTF-32 LE, and UTF-32 BE BOM detection
    var be16Bytes = new byte[] { 0xFE, 0xFF }.Concat(Encoding.BigEndianUnicode.GetBytes("hi")).ToArray();
    using var be16Tr = new SchemaTextReader(new MemoryStream(be16Bytes));
    Assert.AreEqual("hi", be16Tr.ReadRemainder());

    var le32Bytes = new byte[] { 0xFF, 0xFE, 0x00, 0x00 }.Concat(Encoding.UTF32.GetBytes("ok")).ToArray();
    using var le32Tr = new SchemaTextReader(new MemoryStream(le32Bytes));
    Assert.AreEqual("ok", le32Tr.ReadRemainder());

    var be32Bytes = new byte[] { 0x00, 0x00, 0xFE, 0xFF }
        .Concat(new UTF32Encoding(bigEndian: true, byteOrderMark: false).GetBytes("be"))
        .ToArray();
    using var be32Tr = new SchemaTextReader(new MemoryStream(be32Bytes));
    Assert.AreEqual("be", be32Tr.ReadRemainder());
  }

  private sealed class ShortReadStream(
      byte[] data,
      int maxBytesPerRead = 1,
      bool canSeek = true) : Stream {
    private int pos_;

    public override bool CanRead => true;
    public override bool CanSeek => canSeek;
    public override bool CanWrite => false;
    public override long Length => data.Length;
    public override long Position {
      get => canSeek ? this.pos_ : throw new NotSupportedException();
      set => this.pos_ = canSeek ? checked((int) value) : throw new NotSupportedException();
    }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) {
      var remaining = data.Length - this.pos_;
      if (remaining <= 0) {
        return 0;
      }
      var n = Math.Min(remaining, Math.Min(count, maxBytesPerRead));
      Array.Copy(data, this.pos_, buffer, offset, n);
      this.pos_ += n;
      return n;
    }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
  }
}

