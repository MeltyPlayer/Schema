using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class ParallelSequenceAndSparseBuildTests {
  [BinarySchema]
  [BasePositionScope]
  public sealed partial class ParallelStringsPacket : IBinaryConvertible {
    [WElementCountOf(nameof(AsciiStrings))]
    [WElementCountOf(nameof(Utf16Strings))]
    private ushort count_;

    [RElementCount(nameof(count_))]
    [WCharCountOf(nameof(AsciiStrings))]
    private byte[] charLengths_ = [];

    [RElementCount(nameof(count_))]
    [WStringByteCountOf(nameof(Utf16Strings))]
    private ushort[] utf16ByteLengths_ = [];

    [RCharCount(nameof(charLengths_))]
    public string[] AsciiStrings { get; set; } = [];

    [RStringByteCount(nameof(utf16ByteLengths_))]
    [StringEncoding(TextEncoding.Utf16)]
    public string[] Utf16Strings { get; set; } = [];
  }

  [Test]
  public async Task TestParallelStringsCharAndByteCountsRoundTrip() {
    var model = new ParallelStringsPacket {
        AsciiStrings = ["", "alpha", "beta", "gamma"],
        Utf16Strings = ["x", "hello", "日本語", ""],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(model);
  }

  [BinarySchema]
  public sealed partial class FigaTreeStylePacket : IBinaryConvertible {
    [UntilSentinel(byte.MaxValue)]
    [WElementCountOf(nameof(Tracks))]
    private List<byte> trackCounts_ = [];

    [InnerRElementCount(nameof(trackCounts_))]
    public uint[][] Tracks { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class JaggedDerivedAndByteCountPacket : IBinaryConvertible {
    [WElementCountOf(nameof(ByteRows))]
    private byte rowCount_;

    [RElementCount(nameof(rowCount_))]
    [WSequenceByteCountOf(nameof(ByteRows))]
    private ushort[] rowByteCounts_ = [];

    [InnerRSequenceByteCount(nameof(rowByteCounts_))]
    public uint[][] ByteRows { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ParallelScaledPointersAndListsPacket : IBinaryConvertible {
    [WElementCountOf(nameof(Items))]
    [WElementCountOf(nameof(JaggedList))]
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [WPointerTo(nameof(Items), BytesPerUnit = 4, OffsetBias = 4, PointerOrigin = 8)]
    public List<uint> ScaledOffsets { get; } = [];

    [RElementCount(nameof(Count))]
    [WSequenceByteCountOf(nameof(JaggedList))]
    public List<ushort> ListByteCounts { get; } = [];

    [InnerRSequenceByteCount(nameof(ListByteCounts))]
    public List<List<uint>> JaggedList { get; } = [];

    [RAtPointer(nameof(ScaledOffsets), BytesPerUnit = 4, OffsetBias = 4, PointerOrigin = 8)]
    [AlignStart(4)]
    [ElementAlignStart(4)]
    public PointerPayloadItem[] Items { get; set; } = [];
  }

  [Test]
  public async Task TestParallelJaggedCountsAndByteCountsRoundTrip() {
    var figa = new FigaTreeStylePacket {
        Tracks = [[10, 20], [], [30, 40, 50]],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(figa);

    var derived = new JaggedDerivedAndByteCountPacket {
        ByteRows = [[1, 2], [], [100, 200, 300]],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(derived);

    var scaledLists = new ParallelScaledPointersAndListsPacket {
        JaggedList = { new() { 7, 8 }, new() { 9 } },
        Items = [
            new() { Id = 4, Weight = 4.25f },
            new() { Id = 5, Weight = 5.25f },
        ],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(scaledLists, assertExactLength: false);
  }

  [BinarySchema]
  public sealed partial class PointerPayloadItem : IBinaryConvertible {
    public ushort Id { get; set; }
    public float Weight { get; set; }
  }

  [BinarySchema]
  public sealed partial class PointerPayloadStruct : IBinaryConvertible {
    public byte Tag { get; set; }
    public uint Value { get; set; }
  }

  [BinarySchema]
  [BasePositionScope]
  public sealed partial class ParallelForwardPointersPacket : IBinaryConvertible {
    [WElementCountOf(nameof(Items))]
    [WElementCountOf(nameof(NullableStrings))]
    [WElementCountOf(nameof(NullableStructs))]
    private byte count_;

    [RElementCount(nameof(count_))]
    [WPointerTo(nameof(Items))]
    private uint[] itemOffsets_ = [];

    [RElementCount(nameof(count_))]
    [WPointerToOrNull(nameof(NullableStrings), 0)]
    private uint[] nullableStringOffsets_ = [];

    [RElementCount(nameof(count_))]
    [WPointerToOrNull(nameof(NullableStructs), -1)]
    private int[] nullableStructOffsets_ = [];

    public uint MagicGap { get; set; } = 0x11223344;

    [RAtPointer(nameof(itemOffsets_))]
    [AlignStart(4)]
    public PointerPayloadItem[] Items { get; set; } = [];

    [RAtPointerOrNull(nameof(nullableStringOffsets_), 0)]
    [NullTerminated]
    public string?[] NullableStrings { get; set; } = [];

    [RAtPointerOrNull(nameof(nullableStructOffsets_), -1)]
    public PointerPayloadStruct?[] NullableStructs { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ParallelSelfRelativeForwardPacket : IBinaryConvertible {
    [WElementCountOf(nameof(Names))]
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [WPointerTo(nameof(Names), SelfRelative = true)]
    public int[] Offsets { get; set; } = [];

    public uint Divider { get; set; } = 0xCAFEBABE;

    [RAtPointer(nameof(Offsets), SelfRelative = true)]
    [RElementCount(nameof(Count))]
    [NullTerminated]
    public string[] Names { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ParallelBackwardSelfRelativeWritePacket : IBinaryConvertible {
    [WElementCountOf(nameof(Names))]
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [NullTerminated]
    public string[] Names { get; set; } = [];

    public uint Divider { get; set; } = 0xCAFEBABE;

    [RElementCount(nameof(Count))]
    [WPointerTo(nameof(Names), SelfRelative = true)]
    public Memory<int> BackwardOffsets { get; set; }
  }

  [Test]
  public async Task TestParallelPointersForwardBackwardSelfRelativeAndOrNullRoundTrip() {
    var forward = new ParallelForwardPointersPacket {
        Items = [
            new() { Id = 1, Weight = 1.5f },
            new() { Id = 2, Weight = 2.5f },
            new() { Id = 3, Weight = 3.5f },
        ],
        NullableStrings = ["first", null, "third"],
        NullableStructs = [
            new PointerPayloadStruct { Tag = 0xAA, Value = 123 },
            null,
            new PointerPayloadStruct { Tag = 0xBB, Value = 456 },
        ],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        forward,
        assertExactLength: false);

    var selfRelForward = new ParallelSelfRelativeForwardPacket {
        Names = ["zero", "one", "two"],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        selfRelForward,
        assertExactLength: false);

    var backward = new ParallelBackwardSelfRelativeWritePacket {
        Names = ["zero", "one", "two"],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(backward);
    using var bbw = new SchemaBinaryWriter();
    backward.Write(bbw);
    using var bms = new System.IO.MemoryStream();
    bbw.CompleteAndCopyTo(bms);
    using var bbr = new SchemaBinaryReader(bms.ToArray());
    var backwardModel = bbr.ReadNew<ParallelBackwardSelfRelativeWritePacket>();
    Assert.Less(backwardModel.BackwardOffsets.Span[0], 0);
    Assert.Less(backwardModel.BackwardOffsets.Span[1], 0);
    Assert.Less(backwardModel.BackwardOffsets.Span[2], 0);
  }

  [BinarySchema]
  public sealed partial class SparseSliceEntry : IBinaryDeserializable {
    [RUntilEof]
    public byte[] Data { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class SparseZeroArchive : IBinaryDeserializable {
    public byte Count { get; private set; }
    public uint EndOffset { get; private set; }

    [RElementCount(nameof(Count))]
    public uint[] Offsets { get; set; } = [];

    [RElementCount(nameof(Count))]
    [RScopedToNextOffset(nameof(Offsets), EndOffset = nameof(EndOffset), SkipZero = true)]
    public SparseSliceEntry?[] Entries { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class InterleavedSiblingArchive : IBinaryDeserializable {
    public uint HeaderSiblingOffset { get; private set; }

    [ElementCount(2)]
    public uint[] PrimaryOffsets { get; set; } = [];

    [ElementCount(2)]
    public uint[] OtherOffsets { get; set; } = [];

    public uint ArchiveEndOffset { get; private set; }

    [ElementCount(2)]
    [RScopedToNextOffset(
        nameof(PrimaryOffsets),
        EndOffset = nameof(ArchiveEndOffset),
        SkipZero = true,
        SiblingOffsets = [nameof(HeaderSiblingOffset), nameof(OtherOffsets)])]
    public SparseSliceEntry?[] PrimaryEntries { get; set; } = [];
  }

  [Test]
  public void TestScopedToNextOffsetSkipZeroAndSiblingOffsets() {
    // Sparse: [0, p1, 0, 0, p4, 0] -> p1 extends up to p4, p4 extends up to EndOffset
    var bw = new SchemaBinaryWriter();
    bw.WriteByte(6);
    var endPatch = bw.ReservePatch(IntegerType.UInt32);
    var p1 = bw.CreateLabel();
    var p4 = bw.CreateLabel();
    bw.WriteUInt32(0);
    bw.WritePointerToLabel(IntegerType.UInt32, p1);
    bw.WriteUInt32(0);
    bw.WriteUInt32(0);
    bw.WritePointerToLabel(IntegerType.UInt32, p4);
    bw.WriteUInt32(0);
    bw.MarkLabel(p1);
    bw.WriteBytes([0x11, 0x22, 0x33]);
    bw.MarkLabel(p4);
    bw.WriteBytes([0x44, 0x55]);
    bw.ResolvePatch(endPatch, bw.GetLocalPosition());
    bw.WriteUInt32(0xDEADBEEF);

    using var sparseMs = new System.IO.MemoryStream();
    bw.CompleteAndCopyTo(sparseMs);
    using var sparseBr = new SchemaBinaryReader(sparseMs.ToArray());
    var archive = sparseBr.ReadNew<SparseZeroArchive>();
    Assert.AreEqual(6, archive.Entries.Length);
    Assert.IsNull(archive.Entries[0]);
    CollectionAssert.AreEqual(new byte[] { 0x11, 0x22, 0x33 }, archive.Entries[1]!.Data);
    Assert.IsNull(archive.Entries[2]);
    Assert.IsNull(archive.Entries[3]);
    CollectionAssert.AreEqual(new byte[] { 0x44, 0x55 }, archive.Entries[4]!.Data);
    Assert.IsNull(archive.Entries[5]);

    // SiblingOffsets: interleaved offsets
    // Order on disk: PrimaryOffsets[1] (2 bytes) -> OtherOffsets[0] -> HeaderSiblingOffset -> PrimaryOffsets[0] (3 bytes) -> ArchiveEndOffset
    var sbw = new SchemaBinaryWriter();
    var sibHdr = sbw.CreateLabel();
    var prim0 = sbw.CreateLabel();
    var prim1 = sbw.CreateLabel();
    var oth0 = sbw.CreateLabel();
    var oth1 = sbw.CreateLabel();
    sbw.WritePointerToLabel(IntegerType.UInt32, sibHdr);
    sbw.WritePointerToLabel(IntegerType.UInt32, prim0);
    sbw.WritePointerToLabel(IntegerType.UInt32, prim1);
    sbw.WritePointerToLabel(IntegerType.UInt32, oth0);
    sbw.WritePointerToLabel(IntegerType.UInt32, oth1);
    var sibEnd = sbw.ReservePatch(IntegerType.UInt32);

    sbw.MarkLabel(prim1);
    sbw.WriteBytes([0xA1, 0xA2]);
    sbw.MarkLabel(oth0);
    sbw.WriteBytes([0xB1]);
    sbw.MarkLabel(sibHdr);
    sbw.WriteBytes([0xC1, 0xC2]);
    sbw.MarkLabel(prim0);
    sbw.WriteBytes([0xD1, 0xD2, 0xD3]);
    sbw.MarkLabel(oth1);
    sbw.WriteBytes([0xE1]);
    sbw.ResolvePatch(sibEnd, sbw.GetLocalPosition());

    using var sibMs = new System.IO.MemoryStream();
    sbw.CompleteAndCopyTo(sibMs);
    using var sibBr = new SchemaBinaryReader(sibMs.ToArray());
    var sibArchive = sibBr.ReadNew<InterleavedSiblingArchive>();
    CollectionAssert.AreEqual(new byte[] { 0xD1, 0xD2, 0xD3 }, sibArchive.PrimaryEntries[0]!.Data);
    CollectionAssert.AreEqual(new byte[] { 0xA1, 0xA2 }, sibArchive.PrimaryEntries[1]!.Data);
  }
}
