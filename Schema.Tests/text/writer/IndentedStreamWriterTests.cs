using System;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.text.reader;


namespace schema.text.writer;

internal sealed class IndentedStreamWriterTests {
  [Test]
  public void TestWriteCharWritesNewlineAndTabsAndCorrectTabStops() {
    using var ms = new MemoryStream();
    var sw = new IndentedStreamWriter(ms, 4);

    sw.WriteString("a");
    Assert.AreEqual(1, sw.IndexInLine);

    sw.WriteChar('\t');
    // At index 1 with tab width 4, advancing to next tab stop adds 3 (1 -> 4).
    Assert.AreEqual(4, sw.IndexInLine);

    sw.EnterBlockAndIndent();
    Assert.AreEqual(1, sw.LineNumber);
    Assert.AreEqual(4, sw.IndexInLine);

    sw.WriteString("x");
    sw.ExitBlockAndOutdent();
    Assert.AreEqual(2, sw.LineNumber);
    Assert.AreEqual(0, sw.IndexInLine);

    var output = Encoding.ASCII.GetString(ms.ToArray());
    Assert.AreEqual("a\t\n\tx\n", output);
  }

  [Test]
  public void TestWriteCharsAndStringsOmitTrailingSeparator() {
    using var ms = new MemoryStream();
    var sw = new IndentedStreamWriter(ms, 4);

    sw.WriteChars(['a', 'b', 'c'], ", ");
    sw.WriteChar('|');
    sw.WriteStrings(["one", "two"], "::");
    sw.WriteChar('|');
    sw.WriteChars([], ",");
    sw.WriteStrings([], ",");

    var output = Encoding.ASCII.GetString(ms.ToArray());
    Assert.AreEqual("a, b, c|one::two|", output);
  }

  [Test]
  public void TestIndentedStreamWriterValidationAndNonLatin1CharFallback() {
    using var ms = new MemoryStream();
    Assert.Throws<ArgumentNullException>(() => _ = new IndentedStreamWriter(null!, 4));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new IndentedStreamWriter(ms, 0));

    var sw = new IndentedStreamWriter(ms, 4);
    Assert.Throws<InvalidOperationException>(() => sw.ExitBlockAndOutdent());

    sw.WriteChar('\u2603');
    Assert.AreEqual("?", Encoding.ASCII.GetString(ms.ToArray()));
  }

  [Test]
  public void TestLargeBufferedStringExceedingInternalScratchBuffer() {
    using var ms = new MemoryStream();
    var sw = new IndentedStreamWriter(ms, 2);
    sw.EnterBlockAndIndent();
    var chunk = new string('k', 700) + "\n\t" + new string('m', 700);
    sw.WriteString(chunk);

    var expected = "\n\t" + new string('k', 700) + "\n\t\t" + new string('m', 700);
    Assert.AreEqual(expected, Encoding.ASCII.GetString(ms.ToArray()));
    Assert.AreEqual(2, sw.LineNumber);
    Assert.AreEqual(704, sw.IndexInLine);
  }

  [Test]
  public void TestIndentedStreamWriterToSchemaTextReaderRoundTrip() {
    using var ms = new MemoryStream();
    var sw = new IndentedStreamWriter(ms, 4);

    sw.WriteString("block {");
    sw.EnterBlockAndIndent();
    sw.WriteStrings(["alpha", "beta", "gamma"], ",");
    sw.WriteChar('\n');
    sw.WriteChars(['X', 'Y', 'Z'], ";");
    sw.ExitBlockAndOutdent();
    sw.WriteString("}");

    ms.Position = 0;
    using var tr = new SchemaTextReader(ms);
    tr.AssertString("block {");
    tr.SkipWhitespace();
    CollectionAssert.AreEqual(
        new[] { "alpha", "beta", "gamma" },
        tr.ReadStrings([','], ['\n']));
    tr.SkipWhitespace();
    CollectionAssert.AreEqual(
        new[] { "X", "Y", "Z" },
        tr.ReadStrings([';'], ['\n']));
    tr.SkipWhitespace();
    tr.AssertString("}");
    Assert.IsTrue(tr.Eof);
  }

  [Test]
  public void TestDeepIndentTabsControlAndNonAsciiFallback() {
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

