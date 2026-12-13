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
    Assert.AreEqual(expected, br.ReadSNorm8());
  }

  [Test]
  [TestCase(new byte[] { 0x00, 0x80 }, -1f)]
  [TestCase(new byte[] { 0x01, 0x80 }, -1f)]
  [TestCase(new byte[] { 0x00, 0x00 }, 0f)]
  [TestCase(new byte[] { 0xFF, 0x7F }, 1f)]
  public void TestReadSn16ExactBounds(byte[] bytes, float expected) {
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.AreEqual(expected, br.ReadSNorm16());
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
    bw.WriteSNorm8(input);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new[] { expectedByte }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadSNorm8();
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
    bw.WriteSNorm16(input);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(expectedBytes, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes),
                                          Endianness.LittleEndian);
    var read = br.ReadSNorm16();
    Assert.That(read, Is.InRange(-1f, 1f));
  }

  [Test]
  public async Task TestWriteUn8AndUn16ClampAndRound() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteUNorm8(-0.25f);
    bw.WriteUNorm8(1.5f);
    bw.WriteUNorm8(0.998f / 255f * 100f); // ~100.0 / 255 -> rounds to 100 instead of 99!
    bw.WriteUNorm16(-0.5f);
    bw.WriteUNorm16(2.0f);
    bw.WriteUNorm16(99.9f / 65535f); // rounds to 100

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

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestBulkSpecialNumberArraysAcrossChunkBoundaries(
      Endianness endianness) {
    // Counts > 256 (for stackalloc batching) and > 4096 bytes total per array
    // to exercise DelayedContentOutputStream chunk transitions and reader tail decode.
    const int count = 1503; // odd and non-power-of-two

    var normalized01 = new float[count];
    var normalizedSigned = new float[count];
    var halves = new float[count];
    var int24s = new int[count];
    var uint24s = new uint[count];
    var decimals = new decimal[count];

    for (var i = 0; i < count; ++i) {
      normalized01[i] = (i % 256) / 255f;
      normalizedSigned[i] = ((i % 255) - 127) / 127f;
      halves[i] = (i - 750) * 0.25f;
      int24s[i] = ((i * 7919) % 0x1000000) - 0x800000;
      uint24s[i] = (uint) ((i * 7919) % 0x1000000);
      decimals[i] = (i - 750) * 1.125m;
    }

    var bw = new SchemaBinaryWriter(endianness);
    bw.WriteUNorm8s(normalized01);
    bw.WriteSNorm8s(normalizedSigned);
    bw.WriteUNorm16s(normalized01);
    bw.WriteSNorm16s(normalizedSigned);
    bw.WriteHalves(halves);
    bw.WriteInt24s(int24s);
    bw.WriteUInt24s(uint24s);
    bw.WriteDecimals(decimals);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(new MemoryStream(bytes), endianness);

    var readUn8 = br.ReadUNorm8s(count);
    var readSn8 = br.ReadSNorm8s(count);
    var readUn16 = br.ReadUNorm16s(count);
    var readSn16 = br.ReadSNorm16s(count);
    var readHalves = br.ReadHalves(count);
    var readInt24s = br.ReadInt24s(count);
    var readUInt24s = br.ReadUInt24s(count);
    var readDecimals = br.ReadDecimals(count);

    for (var i = 0; i < count; ++i) {
      Assert.AreEqual(normalized01[i], readUn8[i], 0.005f);
      Assert.AreEqual(normalizedSigned[i], readSn8[i], 0.01f);
      Assert.AreEqual(normalized01[i], readUn16[i], 0.0001f);
      Assert.AreEqual(normalizedSigned[i], readSn16[i], 0.0001f);
      Assert.AreEqual(halves[i], readHalves[i], 0.5f);
    }

    CollectionAssert.AreEqual(int24s, readInt24s);
    CollectionAssert.AreEqual(uint24s, readUInt24s);
    CollectionAssert.AreEqual(decimals, readDecimals);
    Assert.AreEqual(bytes.Length, br.Position);
  }
}

