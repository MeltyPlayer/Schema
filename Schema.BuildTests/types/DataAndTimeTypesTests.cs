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

  [BinarySchema]
  public partial class SizedChunk16Container : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 2)]
    public ushort Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 2)]
    public SamplePayload Data { get; set; } = new();
  }

  [BinarySchema]
  public partial class SizedChunk64Container : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    public ulong Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 8)]
    public SamplePayload Data { get; set; } = new();
  }

  [BinarySchema]
  [Magic("M1")]
  public partial class Magic16HeaderChunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 4)]
    public ushort Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 4)]
    public SamplePayload Data { get; set; } = new();
  }

  [BinarySchema]
  [Magic("MAGC")]
  public partial class Magic32HeaderChunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    public uint Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 8)]
    public SamplePayload Data { get; set; } = new();
  }

  [BinarySchema]
  [Magic("MAG64")]
  public partial class Magic64Chunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data))]
    public ulong Size { get; set; }

    [RScopedSize(nameof(Size))]
    public SamplePayload Data { get; set; } = new();
  }

  [BinarySchema]
  [Magic("NOPE")]
  public partial class WrongMagic32HeaderChunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    public uint Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 8)]
    public SamplePayload Data { get; set; } = new();
  }

  [BinarySchema]
  public partial class UnknownRawBytePayload : IBinaryConvertible {
    [RUntilEof]
    public byte[] Bytes { get; set; } = [];
  }

  [BinarySchema]
  public partial class UnknownRawHeaderChunk : IBinaryConvertible {
    public FourCc Magic { get; set; }

    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    public uint Size { get; private set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 8)]
    public UnknownRawBytePayload Data { get; set; } = new();
  }

  [BinarySchema]
  public partial class SizedChunk32With100Header : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 100)]
    public uint Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 100)]
    public SamplePayload Data { get; set; } = new();
  }

  [Test]
  public async Task TestSizedAndMagicChunks16_32_64() {
    var payload = new SamplePayload { Value = 0x12345678, Flags = 0xABCD };

    await AssertChunkRoundTrips(
        new SizedChunk16Container { Data = payload },
        () => new SizedChunk16Container(),
        8,
        c => c.Data,
        async c => {
          var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
          c.Write(bw);
          Assert.AreEqual((ushort) 8, BitConverter.ToUInt16(await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw), 0));
        });

    await AssertChunkRoundTrips(
        new SizedChunk64Container { Data = payload },
        () => new SizedChunk64Container(),
        14,
        c => c.Data,
        async c => {
          var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
          c.Write(bw);
          Assert.AreEqual(14UL, BitConverter.ToUInt64(await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw), 0));
        });

    await AssertChunkRoundTrips(
        new Magic16HeaderChunk { Data = payload },
        () => new Magic16HeaderChunk(),
        10,
        c => c.Data);

    var magic32 = new Magic32HeaderChunk { Data = payload };
    await AssertChunkRoundTrips(
        magic32,
        () => new Magic32HeaderChunk(),
        14,
        c => c.Data);

    await AssertChunkRoundTrips(
        new Magic64Chunk { Data = payload },
        () => new Magic64Chunk(),
        19,
        c => c.Data);

    // Wrong magic should throw on read.
    var bwWrong = new SchemaBinaryWriter(Endianness.LittleEndian);
    magic32.Write(bwWrong);
    var bytesWrong = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwWrong);
    using var brWrong = new SchemaBinaryReader(bytesWrong, Endianness.LittleEndian);
    var wrongMagic = new WrongMagic32HeaderChunk();
    Assert.Catch<Exception>(() => wrongMagic.Read(brWrong));
  }

  private static async Task AssertChunkRoundTrips<TChunk>(
      TChunk src,
      Func<TChunk> createDst,
      int expectedTotalBytes,
      Func<TChunk, SamplePayload> getData,
      Func<TChunk, Task>? assertWritten = null)
      where TChunk : IBinaryConvertible {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    if (assertWritten != null) {
      await assertWritten(src);
    }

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
    var chunk = new UnknownRawHeaderChunk {
        Magic = "UNKN",
        Data = new UnknownRawBytePayload { Bytes = [1, 2, 3, 4, 5] },
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    chunk.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(8 + 5, bytes.Length);
    Assert.AreEqual(13u, BitConverter.ToUInt32(bytes, 4));

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var readChunk = new UnknownRawHeaderChunk();
    readChunk.Read(br);
    Assert.AreEqual((FourCc) "UNKN", readChunk.Magic);
    Assert.AreEqual(13u, readChunk.Size);
    CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5 }, readChunk.Data.Bytes);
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

  [Test]
  public void TestFourCcTimestampDosDateTimeAndChunkHelpersAndGuards() {
    Assert.Throws<ArgumentException>(() => _ = new FourCc("ABC"));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new FourCc("AB\u00E9D"));
    var leCc = FourCc.FromLittleEndianUInt32(0x44434241u);
    var beCc = FourCc.FromBigEndianUInt32(0x41424344u);
    Assert.AreEqual(leCc, beCc);
    Assert.AreEqual("ABCD", (string) leCc);
    Assert.AreEqual(0x44434241u, leCc.ToLittleEndianUInt32());
    Assert.AreEqual(leCc.GetHashCode(), beCc.GetHashCode());
    Assert.IsTrue(leCc == beCc);
    Assert.IsFalse(leCc != beCc);

    var t32a = UnixTimestamp32.FromDateTime(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    var t32b = new UnixTimestamp32(t32a.Seconds + 10);
    Assert.Less(t32a.CompareTo(t32b), 0);
    Assert.IsTrue(t32a < t32b && t32b > t32a && t32a <= t32b && t32b >= t32a && t32a != t32b);
    _ = t32a.ToDateTimeUtc();
    _ = t32a.ToString();

    var t64a = UnixTimestamp64.FromMilliseconds(1_700_000_000_000L);
    var t64b = new UnixTimestamp64(t64a.Seconds + 5);
    Assert.Less(t64a.CompareTo(t64b), 0);
    Assert.IsTrue(t64a < t64b && t64b > t64a && t64a <= t64b && t64b >= t64a && t64a != t64b);
    Assert.AreEqual(1_700_000_000_000L, t64a.ToUnixTimeMilliseconds());
    _ = t64a.ToString();

    Assert.Throws<ArgumentOutOfRangeException>(() => DosDateTime.FromDateTime(new DateTime(1979, 12, 31)));
    var badDos = new DosDateTime(0, 0);
    Assert.False(badDos.TryToDateTime(out _));
    Assert.Throws<InvalidOperationException>(() => badDos.ToDateTime());
    _ = badDos.ToString();
    _ = badDos.GetHashCode();

    var sizedNegative = new SizedChunk32With100Header();
    using var zeroSizeBr = new SchemaBinaryReader(new byte[] { 4, 0, 0, 0, 0, 0, 0, 0 });
    Assert.Catch<Exception>(() => sizedNegative.Read(zeroSizeBr));
  }
}
