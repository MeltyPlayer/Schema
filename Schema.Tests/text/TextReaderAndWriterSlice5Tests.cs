using System;
using System.IO;
using System.Linq;
using System.Text;

using NUnit.Framework;

using schema.text.writer;
using schema.util.asserts;
using schema.util.streams;


namespace schema.text.reader;

internal sealed class TextReaderAndWriterSlice5Tests {
  private static MemoryStream MakeStream(string text, Encoding? encoding = null)
    => new((encoding ?? Encoding.UTF8).GetBytes(text));

  [Test]
  public void TestAllNumberSequenceAndIncludingEmptyOverloads() {
    var decLine = "1,2,3;";
    var hexLine = "A,1F;";
    var signedLine = "-1,2,-3;";
    var floatLine = "1.5,-2.5;";

    using (var tr = new SchemaTextReader(MakeStream(
               decLine + hexLine +
               signedLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               floatLine + floatLine))) {
      CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, tr.ReadBytes(',', ';'));
      CollectionAssert.AreEqual(new byte[] { 0xA, 0x1F }, tr.ReadHexBytes(',', ';'));
      CollectionAssert.AreEqual(new sbyte[] { -1, 2, -3 }, tr.ReadSBytes(',', ';'));
      CollectionAssert.AreEqual(new sbyte[] { 0xA, 0x1F }, tr.ReadHexSBytes(',', ';'));
      CollectionAssert.AreEqual(new short[] { -1, 2, -3 }, tr.ReadInt16s(',', ';'));
      CollectionAssert.AreEqual(new short[] { 0xA, 0x1F }, tr.ReadHexInt16s(',', ';'));
      CollectionAssert.AreEqual(new ushort[] { 1, 2, 3 }, tr.ReadUInt16s(',', ';'));
      CollectionAssert.AreEqual(new ushort[] { 0xA, 0x1F }, tr.ReadHexUInt16s(',', ';'));
      CollectionAssert.AreEqual(new int[] { -1, 2, -3 }, tr.ReadInt32s(',', ';'));
      CollectionAssert.AreEqual(new int[] { 0xA, 0x1F }, tr.ReadHexInt32s(',', ';'));
      CollectionAssert.AreEqual(new uint[] { 1, 2, 3 }, tr.ReadUInt32s(',', ';'));
      CollectionAssert.AreEqual(new uint[] { 0xA, 0x1F }, tr.ReadHexUInt32s(',', ';'));
      CollectionAssert.AreEqual(new long[] { -1, 2, -3 }, tr.ReadInt64s(',', ';'));
      CollectionAssert.AreEqual(new long[] { 0xA, 0x1F }, tr.ReadHexInt64s(',', ';'));
      CollectionAssert.AreEqual(new ulong[] { 1, 2, 3 }, tr.ReadUInt64s(',', ';'));
      CollectionAssert.AreEqual(new ulong[] { 0xA, 0x1F }, tr.ReadHexUInt64s(',', ';'));
      CollectionAssert.AreEqual(new float[] { 1.5f, -2.5f }, tr.ReadSingles(',', ';'));
      CollectionAssert.AreEqual(new double[] { 1.5, -2.5 }, tr.ReadDoubles(',', ';'));
    }

    ReadOnlySpan<char> spSep = [','];
    ReadOnlySpan<char> spTerm = [';'];
    using (var tr = new SchemaTextReader(MakeStream(
               decLine + hexLine +
               signedLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               floatLine + floatLine))) {
      CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, tr.ReadBytes(spSep, spTerm));
      CollectionAssert.AreEqual(new byte[] { 0xA, 0x1F }, tr.ReadHexBytes(spSep, spTerm));
      CollectionAssert.AreEqual(new sbyte[] { -1, 2, -3 }, tr.ReadSBytes(spSep, spTerm));
      CollectionAssert.AreEqual(new sbyte[] { 0xA, 0x1F }, tr.ReadHexSBytes(spSep, spTerm));
      CollectionAssert.AreEqual(new short[] { -1, 2, -3 }, tr.ReadInt16s(spSep, spTerm));
      CollectionAssert.AreEqual(new short[] { 0xA, 0x1F }, tr.ReadHexInt16s(spSep, spTerm));
      CollectionAssert.AreEqual(new ushort[] { 1, 2, 3 }, tr.ReadUInt16s(spSep, spTerm));
      CollectionAssert.AreEqual(new ushort[] { 0xA, 0x1F }, tr.ReadHexUInt16s(spSep, spTerm));
      CollectionAssert.AreEqual(new int[] { -1, 2, -3 }, tr.ReadInt32s(spSep, spTerm));
      CollectionAssert.AreEqual(new int[] { 0xA, 0x1F }, tr.ReadHexInt32s(spSep, spTerm));
      CollectionAssert.AreEqual(new uint[] { 1, 2, 3 }, tr.ReadUInt32s(spSep, spTerm));
      CollectionAssert.AreEqual(new uint[] { 0xA, 0x1F }, tr.ReadHexUInt32s(spSep, spTerm));
      CollectionAssert.AreEqual(new long[] { -1, 2, -3 }, tr.ReadInt64s(spSep, spTerm));
      CollectionAssert.AreEqual(new long[] { 0xA, 0x1F }, tr.ReadHexInt64s(spSep, spTerm));
      CollectionAssert.AreEqual(new ulong[] { 1, 2, 3 }, tr.ReadUInt64s(spSep, spTerm));
      CollectionAssert.AreEqual(new ulong[] { 0xA, 0x1F }, tr.ReadHexUInt64s(spSep, spTerm));
      CollectionAssert.AreEqual(new float[] { 1.5f, -2.5f }, tr.ReadSingles(spSep, spTerm));
      CollectionAssert.AreEqual(new double[] { 1.5, -2.5 }, tr.ReadDoubles(spSep, spTerm));
    }

    string[] sSep = [","];
    string[] sTerm = [";"];
    using (var tr = new SchemaTextReader(MakeStream(
               decLine + hexLine +
               signedLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               signedLine + hexLine +
               decLine + hexLine +
               floatLine + floatLine))) {
      CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, tr.ReadBytes(sSep, sTerm));
      CollectionAssert.AreEqual(new byte[] { 0xA, 0x1F }, tr.ReadHexBytes(sSep, sTerm));
      CollectionAssert.AreEqual(new sbyte[] { -1, 2, -3 }, tr.ReadSBytes(sSep, sTerm));
      CollectionAssert.AreEqual(new sbyte[] { 0xA, 0x1F }, tr.ReadHexSBytes(sSep, sTerm));
      CollectionAssert.AreEqual(new short[] { -1, 2, -3 }, tr.ReadInt16s(sSep, sTerm));
      CollectionAssert.AreEqual(new short[] { 0xA, 0x1F }, tr.ReadHexInt16s(sSep, sTerm));
      CollectionAssert.AreEqual(new ushort[] { 1, 2, 3 }, tr.ReadUInt16s(sSep, sTerm));
      CollectionAssert.AreEqual(new ushort[] { 0xA, 0x1F }, tr.ReadHexUInt16s(sSep, sTerm));
      CollectionAssert.AreEqual(new int[] { -1, 2, -3 }, tr.ReadInt32s(sSep, sTerm));
      CollectionAssert.AreEqual(new int[] { 0xA, 0x1F }, tr.ReadHexInt32s(sSep, sTerm));
      CollectionAssert.AreEqual(new uint[] { 1, 2, 3 }, tr.ReadUInt32s(sSep, sTerm));
      CollectionAssert.AreEqual(new uint[] { 0xA, 0x1F }, tr.ReadHexUInt32s(sSep, sTerm));
      CollectionAssert.AreEqual(new long[] { -1, 2, -3 }, tr.ReadInt64s(sSep, sTerm));
      CollectionAssert.AreEqual(new long[] { 0xA, 0x1F }, tr.ReadHexInt64s(sSep, sTerm));
      CollectionAssert.AreEqual(new ulong[] { 1, 2, 3 }, tr.ReadUInt64s(sSep, sTerm));
      CollectionAssert.AreEqual(new ulong[] { 0xA, 0x1F }, tr.ReadHexUInt64s(sSep, sTerm));
      CollectionAssert.AreEqual(new float[] { 1.5f, -2.5f }, tr.ReadSingles(sSep, sTerm));
      CollectionAssert.AreEqual(new double[] { 1.5, -2.5 }, tr.ReadDoubles(sSep, sTerm));
    }

    var eDec = "1,,2;";
    var eHex = "A,,1F;";
    var eFloat = "1.5,,;";
    var emptyText =
        eDec + eHex +
        eDec + eHex +
        eDec + eHex +
        eDec + eHex +
        eDec + eHex +
        eDec + eHex +
        eDec + eHex +
        eDec + eHex +
        eFloat + eFloat;

    foreach (var mode in new[] { 0, 1, 2 }) {
      using var tr = new SchemaTextReader(MakeStream(emptyText));
      if (mode == 0) {
        CollectionAssert.AreEqual(new byte?[] { 1, null, 2 }, tr.ReadBytesIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new byte?[] { 0xA, null, 0x1F }, tr.ReadHexBytesIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new sbyte?[] { 1, null, 2 }, tr.ReadSBytesIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new sbyte?[] { 0xA, null, 0x1F }, tr.ReadHexSBytesIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new short?[] { 1, null, 2 }, tr.ReadInt16sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new short?[] { 0xA, null, 0x1F }, tr.ReadHexInt16sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new ushort?[] { 1, null, 2 }, tr.ReadUInt16sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new ushort?[] { 0xA, null, 0x1F }, tr.ReadHexUInt16sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new int?[] { 1, null, 2 }, tr.ReadInt32sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new int?[] { 0xA, null, 0x1F }, tr.ReadHexInt32sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new uint?[] { 1, null, 2 }, tr.ReadUInt32sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new uint?[] { 0xA, null, 0x1F }, tr.ReadHexUInt32sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new long?[] { 1, null, 2 }, tr.ReadInt64sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new long?[] { 0xA, null, 0x1F }, tr.ReadHexInt64sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new ulong?[] { 1, null, 2 }, tr.ReadUInt64sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new ulong?[] { 0xA, null, 0x1F }, tr.ReadHexUInt64sIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new float?[] { 1.5f, null, null }, tr.ReadSinglesIncludingEmpty(',', ';'));
        CollectionAssert.AreEqual(new double?[] { 1.5, null, null }, tr.ReadDoublesIncludingEmpty(',', ';'));
      } else if (mode == 1) {
        CollectionAssert.AreEqual(new byte?[] { 1, null, 2 }, tr.ReadBytesIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new byte?[] { 0xA, null, 0x1F }, tr.ReadHexBytesIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new sbyte?[] { 1, null, 2 }, tr.ReadSBytesIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new sbyte?[] { 0xA, null, 0x1F }, tr.ReadHexSBytesIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new short?[] { 1, null, 2 }, tr.ReadInt16sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new short?[] { 0xA, null, 0x1F }, tr.ReadHexInt16sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new ushort?[] { 1, null, 2 }, tr.ReadUInt16sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new ushort?[] { 0xA, null, 0x1F }, tr.ReadHexUInt16sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new int?[] { 1, null, 2 }, tr.ReadInt32sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new int?[] { 0xA, null, 0x1F }, tr.ReadHexInt32sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new uint?[] { 1, null, 2 }, tr.ReadUInt32sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new uint?[] { 0xA, null, 0x1F }, tr.ReadHexUInt32sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new long?[] { 1, null, 2 }, tr.ReadInt64sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new long?[] { 0xA, null, 0x1F }, tr.ReadHexInt64sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new ulong?[] { 1, null, 2 }, tr.ReadUInt64sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new ulong?[] { 0xA, null, 0x1F }, tr.ReadHexUInt64sIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new float?[] { 1.5f, null, null }, tr.ReadSinglesIncludingEmpty(spSep, spTerm));
        CollectionAssert.AreEqual(new double?[] { 1.5, null, null }, tr.ReadDoublesIncludingEmpty(spSep, spTerm));
      } else {
        CollectionAssert.AreEqual(new byte?[] { 1, null, 2 }, tr.ReadBytesIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new byte?[] { 0xA, null, 0x1F }, tr.ReadHexBytesIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new sbyte?[] { 1, null, 2 }, tr.ReadSBytesIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new sbyte?[] { 0xA, null, 0x1F }, tr.ReadHexSBytesIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new short?[] { 1, null, 2 }, tr.ReadInt16sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new short?[] { 0xA, null, 0x1F }, tr.ReadHexInt16sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new ushort?[] { 1, null, 2 }, tr.ReadUInt16sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new ushort?[] { 0xA, null, 0x1F }, tr.ReadHexUInt16sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new int?[] { 1, null, 2 }, tr.ReadInt32sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new int?[] { 0xA, null, 0x1F }, tr.ReadHexInt32sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new uint?[] { 1, null, 2 }, tr.ReadUInt32sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new uint?[] { 0xA, null, 0x1F }, tr.ReadHexUInt32sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new long?[] { 1, null, 2 }, tr.ReadInt64sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new long?[] { 0xA, null, 0x1F }, tr.ReadHexInt64sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new ulong?[] { 1, null, 2 }, tr.ReadUInt64sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new ulong?[] { 0xA, null, 0x1F }, tr.ReadHexUInt64sIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new float?[] { 1.5f, null, null }, tr.ReadSinglesIncludingEmpty(sSep, sTerm));
        CollectionAssert.AreEqual(new double?[] { 1.5, null, null }, tr.ReadDoublesIncludingEmpty(sSep, sTerm));
      }
    }
  }

  [Test]
  public void TestStringMatchingBufferedEncodingsAndIndentedWriter() {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    // SchemaTextReader_String & Matches across multi-chunk UTF-8 stream (> 2048 chars to cross CHAR_BUFFER_SIZE_)
    var longPrefix = new string('x', 2200);
    var bigText = "A" + "bc" + "def" + "p,q;" + "r::s;;" +
                  longPrefix + "END" +
                  longPrefix + "TAIL" +
                  "   word1 " +
                  "1122stop" +
                  "tok1tok2!";

    using (var tr = new SchemaTextReader(MakeStream(bigText, Encoding.UTF8))) {
      tr.AssertChar('A');
      Assert.AreEqual("bc", new string(tr.ReadChars(2)));
      tr.AssertString("de".AsSpan());
      tr.AssertString("f");
      CollectionAssert.AreEqual(new[] { "p", "q" }, tr.ReadStrings(',', ';'));
      CollectionAssert.AreEqual(new[] { "r", "s" }, tr.ReadStrings("::", ";;"));

      Span<char> smallBuf = stackalloc char[16];
      var spanEnd = tr.ReadUpToAndPastTerminatorSpan("END".Length == 3 ? 'D' : 'D', smallBuf);
      Assert.AreEqual(longPrefix + "EN", spanEnd.ToString());

      Span<char> bigBuf = new char[2500];
      var spanTail = tr.ReadUpToStartOfTerminatorSpan(['T'], bigBuf);
      Assert.AreEqual(longPrefix, spanTail.ToString());
      Assert.AreEqual("TAIL", tr.ReadString(4));

      Assert.AreEqual("word1", tr.ReadWordSpan(smallBuf).ToString());
      tr.SkipManyIfPresent(" ");
      Assert.IsFalse(tr.TryReadUpToStartOfTerminator('s', smallBuf.Slice(0, 2), out _));
      Assert.IsTrue(tr.TryReadUpToStartOfTerminator("s".AsSpan(), smallBuf, out var cw) && cw == 4);
      Assert.AreEqual(string.Empty, tr.ReadUpToAndPastTerminator((ReadOnlySpan<string>) ["stop"]));

      ReadOnlySpan<string> multiMatches = ["tok1", "tok2"];
      Assert.AreEqual("tok1tok2", tr.ReadWhile(multiMatches));
      tr.SkipOnceIfPresent(['!']);
      Assert.IsTrue(tr.Eof);
    }

    // String/Span terminators, empty terminators, and multi-chunk UTF-8/UTF-16/ShiftJIS streams
    var multiStr = new string('a', 2300) + "||DONE" + new string('b', 2300) + "ZZZ" + "tailEnd";
    using (var tr = new SchemaTextReader(MakeStream(multiStr, Encoding.UTF8))) {
      Assert.AreEqual(new string('a', 2300), tr.ReadUpToAndPastTerminator((ReadOnlySpan<string>) ["||DONE"]));
      tr.SkipUpToStartOfTerminator("ZZZ");
      Assert.IsTrue(tr.Matches("ZZZ"));
      Assert.AreEqual("tailEnd", tr.ReadUpToStartOfTerminator(ReadOnlySpan<string>.Empty));
    }

    using (var trSkip = new SchemaTextReader(MakeStream(new string('k', 2300) + "MID" + new string('m', 2300) + "FINrest"))) {
      trSkip.SkipUpToAndPastTerminator("MID");
      trSkip.SkipUpToStartOfTerminator(['F']);
      trSkip.AssertString("FIN");
      Assert.AreEqual("rest", trSkip.ReadUpToAndPastTerminator(ReadOnlySpan<char>.Empty));
    }

    // Surrogates/multi-byte UTF-8, ShiftJis (DecodeVariableEncodingIntoCharBuf_), and UTF-16
    var utf8Emoji = string.Concat(Enumerable.Repeat("hé🚀", 700)) + "!";
    using (var trU8 = new SchemaTextReader(MakeStream(utf8Emoji, Encoding.UTF8))) {
      var readU8 = trU8.ReadUpToAndPastTerminator('!');
      Assert.AreEqual(700 * 4, readU8.Length);
    }
    var sjisText = string.Concat(Enumerable.Repeat("フーバー", 600)) + ";";
    using (var trSjis = new SchemaTextReader(MakeStream(sjisText, Encoding.GetEncoding(932)), Encoding.GetEncoding(932))) {
      var readSjis = trSjis.ReadUpToAndPastTerminator(';');
      Assert.AreEqual(2400, readSjis.Length);
    }
    var u16Text = string.Concat(Enumerable.Repeat("xy", 1200)) + "!";
    using (var trU16 = new SchemaTextReader(MakeStream(u16Text, Encoding.Unicode), Encoding.Unicode)) {
      var readU16 = trU16.ReadUpToAndPastTerminator('!');
      Assert.AreEqual(2400, readU16.Length);
    }

    // Negative counts & assertion failure
    using (var errTr = new SchemaTextReader(MakeStream("hi"))) {
      Assert.Throws<ArgumentOutOfRangeException>(() => errTr.ReadChars(-1));
      Assert.Throws<ArgumentOutOfRangeException>(() => errTr.ReadString(-1));
      Assert.Throws<Asserts.AssertionException>(() => errTr.AssertString("nope".AsSpan()));
    }

    // IndentedStreamWriter large line/indent/tab/non-ascii
    using var outMs = new MemoryStream();
    var iw = new IndentedStreamWriter(outMs, 4);
    for (var i = 0; i < 70; ++i) {
      iw.EnterBlockAndIndent();
    }
    iw.WriteString("hello\tworld\u2603\n");
    iw.WriteString(new string('z', 500));
    Assert.Greater(outMs.Length, 500);
  }
}
