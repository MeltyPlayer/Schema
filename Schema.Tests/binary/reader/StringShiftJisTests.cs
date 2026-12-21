using System.IO;
using System.Text;

using NUnit.Framework;

using schema.binary.attributes;


namespace schema.binary;

public class StringShiftJisTests {
  private MemoryStream ToShiftJisStream_(string str) {
    var ms = new MemoryStream();
    using var sw = new StreamWriter(ms, Encoding.GetEncoding(932), leaveOpen: true);
    sw.Write(str);
    sw.Flush();
    ms.Position = 0;
    return ms;
  }

  [Test]
  [TestCase("foobar")]
  [TestCase("フーバー")]
  public void TestReadChars(string str) {
    using var ms = this.ToShiftJisStream_(str);
    using var br = new SchemaBinaryReader(ms);
    CollectionAssert.AreEqual(str, br.ReadChars(TextEncoding.ShiftJis, str.Length));
  }

  [Test]
  [TestCase("foobar")]
  [TestCase("フーバー")]
  public void TestString(string str) {
    using var ms = this.ToShiftJisStream_(str);
    using var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(str, br.ReadString(TextEncoding.ShiftJis, str.Length));
  }

  [Test]
  public void TestReadNT() {
    var str = "string 1\0string 2\0string 3";
    using var ms = this.ToShiftJisStream_(str);
    using var br = new SchemaBinaryReader(ms);
    Assert.AreEqual("string 1", br.ReadNullTerminatedString(TextEncoding.ShiftJis));
    Assert.AreEqual("string 2", br.ReadNullTerminatedString(TextEncoding.ShiftJis));
    Assert.AreEqual("string 3", br.ReadNullTerminatedString(TextEncoding.ShiftJis));
    Assert.AreEqual(str.Length, br.Position);
  }

  [Test]
  public void TestCodePageEncodingsResolveLazily() {
    Assert.AreEqual(28591, TextEncoding.Latin1.GetEncoding(Endianness.LittleEndian).CodePage);
    Assert.AreEqual(1252, TextEncoding.Windows1252.GetEncoding(Endianness.LittleEndian).CodePage);
    Assert.AreEqual(932, TextEncoding.ShiftJis.GetEncoding(Endianness.LittleEndian).CodePage);
  }
}