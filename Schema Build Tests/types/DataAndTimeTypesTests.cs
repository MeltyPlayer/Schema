using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types.data;
using schema.binary.types.time;


namespace build.types;

internal partial class DataAndTimeTypesTests {
  [BinarySchema]
  public partial class SamplePayload : IBinaryConvertible {
    public uint Value { get; set; }
    public ushort Flags { get; set; }
  }

  [BinarySchema]
  [BigEndian]
  public partial class BigEndianContainer : IBinaryConvertible {
    public FourCc Tag { get; set; }
    public UnixTimestamp32 Created { get; set; }
    public UnixTimestamp64 Updated { get; set; }
    public DosDateTime Modified { get; set; }
  }

  [BinarySchema]
  public partial class BlittableArraysContainer : IBinaryConvertible {
    [ElementCount(2)]
    public FourCc[] Tags { get; set; } = [];

    [ElementCount(2)]
    public UnixTimestamp32[] Timestamps { get; set; } = [];

    [ElementCount(2)]
    public DosDateTime[] DosDates { get; set; } = [];
  }

  [Test]
  public async Task TestFourCcPreservesStreamOrderInLittleAndBigEndian() {
    var fourCc = new FourCc("J3D2");
    Assert.AreEqual("J3D2", fourCc.ToString());
    Assert.AreEqual(0x4A334432u, fourCc.ToBigEndianUInt32());

    var bwLe = new SchemaBinaryWriter(Endianness.LittleEndian);
    fourCc.Write(bwLe);
    var leBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwLe);

    var bwBe = new SchemaBinaryWriter(Endianness.BigEndian);
    fourCc.Write(bwBe);
    var beBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwBe);

    CollectionAssert.AreEqual("J3D2"u8.ToArray(), leBytes);
    CollectionAssert.AreEqual("J3D2"u8.ToArray(), beBytes);

    using var brBe = new SchemaBinaryReader(beBytes, Endianness.BigEndian);
    var readBack = new FourCc();
    readBack.Read(brBe);
    Assert.AreEqual(fourCc, readBack);
  }

  [Test]
  public async Task TestSizedAndMagicChunks16_32_64() {
    var payload = new SamplePayload { Value = 0x12345678, Flags = 0xABCD };

    var sized16Default = new SizedChunk16<SamplePayload>(payload);
    await BinarySchemaAssert.WritesAndReadsIdentically(sized16Default);
    Assert.AreEqual(6, sized16Default.Size);

    var sized64Default = new SizedChunk64<SamplePayload>(payload);
    await BinarySchemaAssert.WritesAndReadsIdentically(sized64Default);
    Assert.AreEqual(6UL, sized64Default.Size);

    await AssertChunkRoundTrips(
        new SizedChunk16<SamplePayload>(payload, includedHeaderBytes: 2),
        () => new SizedChunk16<SamplePayload>(includedHeaderBytes: 2),
        8,
        c => c.Data,
        c => Assert.AreEqual((ushort) 8, c.Size));

    await AssertChunkRoundTrips(
        new SizedChunk64<SamplePayload>(payload, includedHeaderBytes: 8),
        () => new SizedChunk64<SamplePayload>(includedHeaderBytes: 8),
        14,
        c => c.Data,
        c => Assert.AreEqual(14UL, c.Size));

    await AssertChunkRoundTrips(
        new MagicChunk16<SamplePayload>("M1", payload, includedHeaderBytes: 4),
        () => new MagicChunk16<SamplePayload>("M1", includedHeaderBytes: 4),
        10,
        c => c.Data,
        c => Assert.AreEqual((ushort) 10, c.Size));

    var magic32 = new MagicChunk32<SamplePayload>("MAGC", payload, includedHeaderBytes: 8);
    await AssertChunkRoundTrips(
        magic32,
        () => new MagicChunk32<SamplePayload>("MAGC", includedHeaderBytes: 8),
        14,
        c => c.Data,
        c => Assert.AreEqual(14u, c.Size));

    await AssertChunkRoundTrips(
        new MagicChunk64<SamplePayload>("MAG64", payload),
        () => new MagicChunk64<SamplePayload>("MAG64"),
        19,
        c => c.Data,
        c => Assert.AreEqual(6UL, c.Size));

    // Wrong magic should throw on read.
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    magic32.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var wrongMagic = new MagicChunk32<SamplePayload>("NOPE", includedHeaderBytes: 8);
    Assert.Catch<Exception>(() => wrongMagic.Read(br));
  }

  private static async Task AssertChunkRoundTrips<TChunk>(
      TChunk src,
      Func<TChunk> createDst,
      int expectedTotalBytes,
      Func<TChunk, SamplePayload> getData,
      Action<TChunk>? assertWritten = null)
      where TChunk : IBinaryConvertible {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    assertWritten?.Invoke(src);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(expectedTotalBytes, bytes.Length);

    var dst = createDst();
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    dst.Read(br);
    Assert.AreEqual(getData(src).Value, getData(dst).Value);
    Assert.AreEqual(getData(src).Flags, getData(dst).Flags);
  }

  [Test]
  public async Task TestUnknownChunkRoundTrip() {
    var chunk = new UnknownChunk("UNKN", [1, 2, 3, 4, 5], includedHeaderBytes: 8);

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    chunk.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(8 + 5, bytes.Length);
    Assert.AreEqual(13u, chunk.Size);

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var readChunk = new UnknownChunk(includedHeaderBytes: 8);
    readChunk.Read(br);
    Assert.AreEqual((FourCc) "UNKN", readChunk.Magic);
    Assert.AreEqual(13u, readChunk.Size);
    CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5 }, readChunk.Data);
  }

  [Test]
  public async Task TestTimestampsAndDosDateTimeAndBlitting() {
    var created = new DateTimeOffset(2025, 6, 15, 14, 30, 12, TimeSpan.Zero);
    var dosDt = new DateTime(2025, 6, 15, 14, 30, 12);

    var bigEndianPacket = new BigEndianContainer {
        Tag = "TIME",
        Created = UnixTimestamp32.FromDateTimeOffset(created),
        Updated = UnixTimestamp64.FromDateTimeOffset(created),
        Modified = DosDateTime.FromDateTime(dosDt),
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(bigEndianPacket);
    Assert.AreEqual(created, bigEndianPacket.Created.ToDateTimeOffset());
    Assert.AreEqual(created, bigEndianPacket.Updated.ToDateTimeOffset());
    Assert.AreEqual(dosDt, bigEndianPacket.Modified.ToDateTime());

    var blittableArrays = new BlittableArraysContainer {
        Tags = ["AAAA", "BBBB"],
        Timestamps = [new UnixTimestamp32(100), new UnixTimestamp32(200)],
        DosDates = [DosDateTime.FromDateTime(dosDt), DosDateTime.FromDateTime(dosDt.AddDays(1))],
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(blittableArrays);
  }
}
