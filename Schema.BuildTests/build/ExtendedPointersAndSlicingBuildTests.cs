using System;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class ExtendedPointersAndSlicingBuildTests {
  [BinarySchema]
  [BasePositionScope]
  [WEmitDeferredAtEnd("Data")]
  public partial class BiasedAndMaskedPointerPacket : IBinaryConvertible {
    [WPointerTo(nameof(BiasedTarget), BytesPerUnit = 4, OffsetBias = 4, PointerOrigin = 8)]
    public uint BiasedPtr { get; private set; }

    public uint Reserved { get; set; } = 0xAABBCCDD;

    [RAtPointer(nameof(BiasedPtr), BytesPerUnit = 4, OffsetBias = 4, PointerOrigin = 8)]
    [WDeferTo("Data")]
    public uint BiasedTarget { get; set; }
  }

  [BinarySchema]
  public partial class MaskedFromEndPacket : IBinaryDeserializable {
    public uint FlaggedPtr { get; set; }

    [RAtPointer(nameof(FlaggedPtr), AddressMask = 0x7FFFFFFF, FromEnd = true)]
    public uint TailValue { get; set; }
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Strings")]
  public partial class NullTerminatedPtrTableModel : IBinaryConvertible {
    [PointersToElements(IntegerType.UInt32)]
    [UntilSentinel(0)]
    [WDeferTo("Strings")]
    [NullTerminated]
    public string[] Entries { get; set; } = [];
  }

  [BinarySchema]
  public partial class NullTerminatedNullablePtrTableModel : IBinaryConvertible {
    [PointersToElementsOrNull(IntegerType.UInt32, -1)]
    [UntilSentinel(0)]
    [NullTerminated]
    public string?[] Entries { get; set; } = [];
  }

  [BinarySchema]
  public partial class AdjacentSliceEntry : IBinaryDeserializable {
    [RUntilEof]
    public byte[] Bytes { get; set; } = [];
  }

  [BinarySchema]
  public partial class AdjacentSliceArchive : IBinaryDeserializable {
    public byte Count { get; private set; }

    public uint TotalSize { get; private set; }

    [RElementCount(nameof(Count))]
    public uint[] Offsets { get; set; } = [];

    [RElementCount(nameof(Count))]
    [RScopedToNextOffset(nameof(Offsets), TotalSize = nameof(TotalSize))]
    public AdjacentSliceEntry[] Chunks { get; set; } = [];
  }

  [Test]
  public async Task TestBiasedAndSubtractedPointerRoundTrip() {
    var model = new BiasedAndMaskedPointerPacket { BiasedTarget = 0x12345678 };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // BiasedPtr (4) + Reserved (4) => deferred Data / BiasedTarget at offset 8.
    // Write: effective = 8 - 4 + 8 = 12 => / 4 = 3.
    Assert.AreEqual(3u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes));
    await BinarySchemaAssert.WritesAndReadsIdentically(model, assertExactLength: false);
  }

  [Test]
  public void TestAddressMaskAndFromEndRead() {
    byte[] data = [
        0x04, 0x00, 0x00, 0x80, // FlaggedPtr: 0x80000004 (high flag bit + 4 from end)
        0x78, 0x56, 0x34, 0x12, // at index 4 (= length 8 - 4)
    ];

    using var br = new SchemaBinaryReader(data);
    var dst = br.ReadNew<MaskedFromEndPacket>();
    Assert.AreEqual(0x12345678u, dst.TailValue);
  }

  [Test]
  public async Task TestNullTerminatedPointerTablesRoundTrip() {
    var src = new NullTerminatedPtrTableModel { Entries = ["alpha", "beta", "gamma"] };
    await BinarySchemaAssert.WritesAndReadsIdentically(src, assertExactLength: false);

    var empty = new NullTerminatedPtrTableModel { Entries = [] };
    await BinarySchemaAssert.WritesAndReadsIdentically(empty, assertExactLength: false);

    var nullableSrc = new NullTerminatedNullablePtrTableModel {
        Entries = ["one", null, "two"],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(nullableSrc, assertExactLength: false);
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Strings")]
  public partial class UInt24ExcludedTerminatorPtrTableModel : IBinaryConvertible {
    [PointersToElements(IntegerType.UInt24)]
    [UntilSentinel(0xFFFFFF, IncludeTerminator = false)]
    [WDeferTo("Strings")]
    [NullTerminated]
    public string[] Entries { get; set; } = [];
  }

  [BinarySchema]
  public partial class EndOffsetSliceArchive : IBinaryDeserializable {
    public byte Count { get; private set; }
    public uint EndOff { get; private set; }

    [RElementCount(nameof(Count))]
    public uint[] Offsets { get; set; } = [];

    [RElementCount(nameof(Count))]
    [RScopedToNextOffset(nameof(Offsets), EndOffset = nameof(EndOff))]
    public AdjacentSliceEntry[] Chunks { get; set; } = [];
  }

  [Test]
  public async Task TestAdjacentOffsetSlicingRead() {
    var bw = new SchemaBinaryWriter();
    bw.WriteByte(3); // Count
    var sizePatch = bw.ReservePatch(IntegerType.UInt32);
    var off0 = bw.CreateLabel();
    var off1 = bw.CreateLabel();
    var off2 = bw.CreateLabel();
    bw.WritePointerToLabel(IntegerType.UInt32, off0);
    bw.WritePointerToLabel(IntegerType.UInt32, off1);
    bw.WritePointerToLabel(IntegerType.UInt32, off2);

    bw.MarkLabel(off0);
    bw.WriteBytes([0x10, 0x20]);
    bw.MarkLabel(off1);
    bw.WriteBytes([0x30, 0x40, 0x50]);
    bw.MarkLabel(off2);
    bw.WriteBytes([0x60]);
    bw.ResolvePatch(sizePatch, bw.GetLocalPosition());

    using var ms = new System.IO.MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    using var br = new SchemaBinaryReader(bytes);
    var archive = br.ReadNew<AdjacentSliceArchive>();
    Assert.AreEqual(3, archive.Chunks.Length);
    CollectionAssert.AreEqual(new byte[] { 0x10, 0x20 }, archive.Chunks[0].Bytes);
    CollectionAssert.AreEqual(new byte[] { 0x30, 0x40, 0x50 }, archive.Chunks[1].Bytes);
    CollectionAssert.AreEqual(new byte[] { 0x60 }, archive.Chunks[2].Bytes);
  }

  [Test]
  public async Task TestUInt24UntilSentinelAndEndOffsetSlicingRoundTrip() {
    var src = new UInt24ExcludedTerminatorPtrTableModel { Entries = ["hi", "u24"] };
    await BinarySchemaAssert.WritesAndReadsIdentically(src, assertExactLength: false);

    var bw = new SchemaBinaryWriter();
    bw.WriteByte(2); // Count
    var endPatch = bw.ReservePatch(IntegerType.UInt32);
    var l0 = bw.CreateLabel();
    var l1 = bw.CreateLabel();
    bw.WritePointerToLabel(IntegerType.UInt32, l0);
    bw.WritePointerToLabel(IntegerType.UInt32, l1);
    bw.MarkLabel(l0);
    bw.WriteBytes([1, 2]);
    bw.MarkLabel(l1);
    bw.WriteBytes([3, 4, 5]);
    bw.ResolvePatch(endPatch, bw.GetLocalPosition());
    bw.WriteBytes([0xFF, 0xEE]); // trailing bytes after EndOff

    using var ms = new System.IO.MemoryStream();
    bw.CompleteAndCopyTo(ms);
    using var br = new SchemaBinaryReader(ms.ToArray());
    var sliced = br.ReadNew<EndOffsetSliceArchive>();
    Assert.AreEqual(2, sliced.Chunks.Length);
    CollectionAssert.AreEqual(new byte[] { 1, 2 }, sliced.Chunks[0].Bytes);
    CollectionAssert.AreEqual(new byte[] { 3, 4, 5 }, sliced.Chunks[1].Bytes);
  }
}
