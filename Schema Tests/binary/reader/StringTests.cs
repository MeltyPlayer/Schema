using System.Text;

using NUnit.Framework;

using schema.testing;


namespace schema.binary;

public class StringTests {
  [Test]
  public void TestAssertChar() {
    var br = new SchemaBinaryReader(SchemaMemoryStream.From(['c']));
    br.AssertChar('c');
  }

  [Test]
  public void TestAssertCharUtf16() {
    var br = new SchemaBinaryReader(SchemaMemoryStream.From(['\u00e9']));
    br.AssertChar(Encoding.Unicode, '\u00e9');
  }

  [Test]
  public void TestAssertString() {
    var br = new SchemaBinaryReader(SchemaMemoryStream.From("cat"));
    br.AssertString("cat");
  }

  [Test]
  public void TestAssertStringUtf16() {
    var br = new SchemaBinaryReader(
        SchemaMemoryStream.From("f\u00e9lin", Encoding.Unicode));
    br.AssertString(Encoding.Unicode, "f\u00e9lin");
  }

  [Test]
  public void TestAssertStringNT() {
    var br = new SchemaBinaryReader(SchemaMemoryStream.From("cat\0"));
    br.AssertNullTerminatedString("cat");
  }

  [Test]
  public void TestAssertStringNTUtf16() {
    var br = new SchemaBinaryReader(
        SchemaMemoryStream.From($"f\u00e9lin\0", Encoding.Unicode));
    br.AssertNullTerminatedString(Encoding.Unicode, "f\u00e9lin");
  }

  [Test]
  [TestCase("\n")]
  [TestCase("\r\n")]
  public void TestReadLine(string newline) {
    var br = new SchemaBinaryReader(SchemaMemoryStream.From($"cat{newline}"));
    Assert.AreEqual("cat", br.ReadLine());
  }

  [Test]
  [TestCase("\n")]
  [TestCase("\r\n")]
  public void TestReadLineUtf16(string newline) {
    var br = new SchemaBinaryReader(
        SchemaMemoryStream.From($"f\u00e9lin{newline}", Encoding.Unicode));
    Assert.AreEqual("f\u00e9lin", br.ReadLine(Encoding.Unicode));
  }

  [Test]
  public void TestReadStringWithEncodingCountsCharsNotBytes() {
    var payload = Encoding.UTF8.GetBytes("Abc\u4f60\u597d!");
    using var ms = new System.IO.MemoryStream(payload);
    using var br = new SchemaBinaryReader(ms);

    Assert.AreEqual("Abc\u4f60\u597d", br.ReadString(Encoding.UTF8, 5));
    Assert.AreEqual((byte) '!', br.ReadByte());
  }
}