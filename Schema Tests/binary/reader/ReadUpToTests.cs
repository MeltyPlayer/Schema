using System.IO;
using System.Text;

using NUnit.Framework;


namespace schema.binary;

internal class ReadUpToTests {
  [Test]
  public void TestReadUpToCharSpanStopsAtTerminator() {
    var data = Encoding.ASCII.GetBytes("hello,world;rest");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("hello", br.ReadUpTo([',', ';']));
    Assert.AreEqual("world", br.ReadUpTo([',', ';']));
    Assert.AreEqual("rest", br.ReadUpTo([',', ';']));
  }

  [Test]
  public void TestReadUpToEncodedCharSpanStopsAtTerminator() {
    var data = Encoding.UTF8.GetBytes("こんにちは,世界;終わり");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("こんにちは", br.ReadUpTo(Encoding.UTF8, [',', ';']));
    Assert.AreEqual("世界", br.ReadUpTo(Encoding.UTF8, [',', ';']));
    Assert.AreEqual("終わり", br.ReadUpTo(Encoding.UTF8, [',', ';']));
  }

  [Test]
  public void TestReadUpToStringSpanHandlesPartialMatchesAndIndices() {
    var data = Encoding.ASCII.GetBytes("a\rb--foobaz!end");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("a\rb--", br.ReadUpTo(["\r\n", "foobaz"]));
    Assert.AreEqual("!end", br.ReadUpTo(["foobar", "foobaz"]));
  }

  [Test]
  public void TestReadUpToEncodedStringSpanHandlesPartialMatchesAndEof() {
    var data = Encoding.UTF8.GetBytes("line\r1--END_tail\r");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("line\r1--", br.ReadUpTo(Encoding.UTF8, ["\r\n", "END_"]));
    Assert.AreEqual("tail\r", br.ReadUpTo(Encoding.UTF8, ["\r\n", "END_"]));
  }
}

