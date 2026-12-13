using System.IO;
using System.Text;

using NUnit.Framework;

using schema.binary.attributes;


namespace schema.binary;

public class StringShiftJisTests {
  private Encoding shiftJis_;

  [OneTimeSetUp]
  public void SetUp() {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    this.shiftJis_ = Encoding.GetEncoding(932);
  }
  
  [Test]
  [TestCase("foobar")]
  [TestCase("フーバー")]
  public void TestReadChars(string str) {
    using var ms = new MemoryStream();
    using var sw = new StreamWriter(ms, this.shiftJis_);
    sw.Write(str);
    sw.Flush();
    ms.Position = 0;

    using var br = new SchemaBinaryReader(ms);
    CollectionAssert.AreEqual(str, br.ReadChars(TextEncoding.ShiftJis, str.Length));
  }

  [Test]
  [TestCase("foobar")]
  [TestCase("フーバー")]
  public void TestString(string str) {
    using var ms = new MemoryStream();
    using var sw = new StreamWriter(ms, this.shiftJis_);
    sw.Write(str);
    sw.Flush();
    ms.Position = 0;

    using var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(str, br.ReadString(TextEncoding.ShiftJis, str.Length));
  }

  [Test]
  public void TestReadNT() {
    var str = "string 1\0string 2\0string 3";

    using var ms = new MemoryStream();
    using var sw = new StreamWriter(ms, this.shiftJis_);
    sw.Write(str);
    sw.Flush();
    ms.Position = 0;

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