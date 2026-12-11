using System.IO;
using System.Text;

using NUnit.Framework;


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
}

