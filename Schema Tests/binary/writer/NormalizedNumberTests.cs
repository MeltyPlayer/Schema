using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.testing;


namespace schema.binary;

internal class NormalizedNumberTests {
  [Test]
  [TestCase(new byte[] { 0x80 }, -1f)]
  [TestCase(new byte[] { 0x81 }, -1f)]
  [TestCase(new byte[] { 0x00 }, 0f)]
  [TestCase(new byte[] { 0x7F }, 1f)]
  public void TestReadSn8ExactBounds(byte[] bytes, float expected) {
    using var br = new SchemaBinaryReader(bytes);
    Assert.AreEqual(expected, br.ReadSn8());
  }

  [Test]
  [TestCase(new byte[] { 0x00, 0x80 }, -1f)]
  [TestCase(new byte[] { 0x01, 0x80 }, -1f)]
  [TestCase(new byte[] { 0x00, 0x00 }, 0f)]
  [TestCase(new byte[] { 0xFF, 0x7F }, 1f)]
  public void TestReadSn16ExactBounds(byte[] bytes, float expected) {
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.AreEqual(expected, br.ReadSn16());
  }

  [Test]
  [TestCase(-1.5f, (byte) 0x81)]
  [TestCase(-1f, (byte) 0x81)]
  [TestCase(0f, (byte) 0x00)]
  [TestCase(1f, (byte) 0x7F)]
  [TestCase(1.5f, (byte) 0x7F)]
  public async Task TestWriteAndReadSn8ClampedRoundTrip(
      float input,
      byte expectedByte) {
    var bw = new SchemaBinaryWriter();
    bw.WriteSn8(input);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new[] { expectedByte }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadSn8();
    Assert.That(read, Is.InRange(-1f, 1f));
  }

  [Test]
  [TestCase(-1.5f, new byte[] { 0x01, 0x80 })]
  [TestCase(-1f, new byte[] { 0x01, 0x80 })]
  [TestCase(0f, new byte[] { 0x00, 0x00 })]
  [TestCase(1f, new byte[] { 0xFF, 0x7F })]
  [TestCase(1.5f, new byte[] { 0xFF, 0x7F })]
  public async Task TestWriteAndReadSn16ClampedRoundTrip(
      float input,
      byte[] expectedBytes) {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteSn16(input);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(expectedBytes, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes),
                                          Endianness.LittleEndian);
    var read = br.ReadSn16();
    Assert.That(read, Is.InRange(-1f, 1f));
  }

  [Test]
  public async Task TestWriteUn8AndUn16ClampAndRound() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteUn8(-0.25f);
    bw.WriteUn8(1.5f);
    bw.WriteUn8(0.998f / 255f * 100f); // ~100.0 / 255 -> rounds to 100 instead of 99!
    bw.WriteUn16(-0.5f);
    bw.WriteUn16(2.0f);
    bw.WriteUn16(99.9f / 65535f); // rounds to 100

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(
        new byte[] {
            0x00,
            0xFF,
            100,
            0x00, 0x00,
            0xFF, 0xFF,
            100, 0x00,
        },
        bytes);
  }
}

