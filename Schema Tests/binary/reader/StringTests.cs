using System.IO;
using System.Text;

using NUnit.Framework;

using schema.binary.attributes;
using schema.testing;
using schema.util.asserts;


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

  [Test]
  public void TestReadUpToInvalidUtf8BeforeTerminatorAndReadCharsPositionRollback() {
    // Incomplete UTF-8 lead byte 0xC3 followed immediately by NUL terminator + 'Z'
    var data = new byte[] { (byte) 'a', 0xC3, 0x00, (byte) 'Z' };
    using var br = new SchemaBinaryReader(data);
    Assert.AreEqual("a\uFFFD", br.ReadNullTerminatedString(Encoding.UTF8));
    Assert.AreEqual((byte) 'Z', br.ReadByte());

    br.Position = 0;
    Assert.Throws<Asserts.AssertionException>(
        () => br.ReadChars(Encoding.UTF8, 10));
    Assert.AreEqual(0, br.Position);
  }

  [Test]
  public void TestMultiChunkEncodedStringsAndAssertsAcrossWindowBoundary() {
    var shiftJis = StringEncodingType.ShiftJis.GetEncoding(Endianness.LittleEndian);
    Encoding[] encodings = [
        Encoding.UTF8,
        shiftJis,
        Encoding.Unicode,
        Encoding.BigEndianUnicode,
        Encoding.UTF32,
        new UTF32Encoding(bigEndian: true, byteOrderMark: false),
    ];

    foreach (var encoding in encodings) {
      // > 9000 bytes so ReadNullTerminatedString / AssertString / AssertNullTerminatedString
      // span multiple 8192-byte buffered reader windows and split chunks mid-character.
      var pattern = encoding == shiftJis
          ? "ab\u3042\u3044c"
          : "ab\u00e9\u4f60\U0001F600c";
      var sb = new StringBuilder(10000);
      while (sb.Length < 2500) {
        sb.Append(pattern);
      }

      var expected = sb.ToString();
      var nullBytes = encoding.GetBytes("\0");
      var strBytes = encoding.GetBytes(expected);

      using var ms = new MemoryStream();
      ms.WriteByte(0x2A); // unaligned start for UTF-16/UTF-32
      ms.Write(strBytes, 0, strBytes.Length);
      ms.Write(nullBytes, 0, nullBytes.Length);
      ms.Write(strBytes, 0, strBytes.Length);
      ms.WriteByte(0x7F);
      ms.Position = 1;

      // Test both array-backed MemoryStream (TryGetBuffer == true) and
      // non-exportable MemoryStream (TryGetBuffer == false, multi-window 8KB refills).
      var allBytes = ms.ToArray();
      foreach (var useWindowedStream in new[] { false, true }) {
        using var testMs = useWindowedStream
            ? new MemoryStream(allBytes, writable: false)
            : new MemoryStream(allBytes);
        testMs.Position = 1;

        using var br = new SchemaBinaryReader(testMs);
        Assert.AreEqual(expected, br.ReadNullTerminatedString(encoding));
        br.AssertString(encoding, expected);
        Assert.AreEqual((byte) 0x7F, br.ReadByte());

        testMs.Position = 1;
        br.Position = 1;
        br.AssertNullTerminatedString(encoding, expected);
        br.AssertString(encoding, expected);
        Assert.AreEqual((byte) 0x7F, br.ReadByte());

        testMs.Position = 1;
        br.Position = 1;
        var mismatch = expected.Substring(0, expected.Length - 1) + "X";
        var ex = Assert.Catch<System.Exception>(
            () => br.AssertNullTerminatedString(encoding, mismatch));
        Assert.That(ex?.Message, Does.Contain("Expected "));
      }
    }
  }
}