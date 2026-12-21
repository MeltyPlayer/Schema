#nullable enable

using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;

namespace build;

internal partial class PointerBaseAndSharedBuildTests {
  public interface IWorldOffsets {
    long MainDataStart { get; }
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Data")]
  public sealed partial class BaseWithRPositionRoot : IBinaryConvertible {
    public uint Magic { get; set; } = 0x57524C44;

    [WPointerTo(nameof(FirstChunk), Base = nameof(MainDataStart))]
    public uint FirstChunkRelOffset { get; private set; }

    [RPosition]
    public long MainDataStart { get; private set; }

    public byte Preamble { get; set; } = 0xAA;

    [RAtPointer(nameof(FirstChunkRelOffset), Base = nameof(MainDataStart))]
    [WDeferTo("Data")]
    public ChunkByte FirstChunk { get; set; } = new();

    [ElementCount(IntegerType.Byte)]
    [PointersToElementsOrNull(
        IntegerType.UInt32,
        nullValue: 0,
        Base = nameof(MainDataStart))]
    [WDeferTo("Data")]
    public ChunkByte?[] SectionChunks { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ChunkByte : IBinaryConvertible {
    public byte Value { get; set; }
  }

  [BinarySchema]
  [ProvideToContext(typeof(IWorldOffsets))]
  public sealed partial class InjectedBaseReadFile
      : IBinaryDeserializable, IWorldOffsets {
    public uint HeaderVersion { get; private set; }

    [RPosition]
    public long MainDataStart { get; private set; }

    public byte Reserved { get; private set; }

    public InjectedBaseTable ChildTable { get; } = new();
  }

  [BinarySchema]
  public sealed partial class InjectedBaseTable : IBinaryDeserializable {
    [InjectFromContext]
    private IWorldOffsets offsets_ = null!;

    [ElementCount(IntegerType.Byte)]
    [RPointersToElementsOrNull(
        IntegerType.UInt32,
        nullValue: 0,
        Base = nameof(offsets_) + "." + nameof(IWorldOffsets.MainDataStart))]
    public ChunkByte?[] Chunks { get; set; } = [];
  }

  [Test]
  public async Task TestBaseWithRPositionRoundTripAndInjectedReadBase() {
    var root = new BaseWithRPositionRoot {
        FirstChunk = new ChunkByte { Value = 0x11 },
        SectionChunks = [
            new ChunkByte { Value = 0x22 },
            null,
            new ChunkByte { Value = 0x33 },
        ],
    };

    var bw = new SchemaBinaryWriter();
    root.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var readBr = new SchemaBinaryReader(new MemoryStream(bytes));
    var readBack = readBr.ReadNew<BaseWithRPositionRoot>();

    Assert.That(readBack.FirstChunkRelOffset, Is.EqualTo(14u));
    Assert.That(readBack.MainDataStart, Is.EqualTo(8L));
    Assert.That(readBack.FirstChunk.Value, Is.EqualTo(0x11));
    Assert.That(readBack.SectionChunks.Length, Is.EqualTo(3));
    Assert.That(readBack.SectionChunks[0]?.Value, Is.EqualTo(0x22));
    Assert.That(readBack.SectionChunks[1], Is.Null);
    Assert.That(readBack.SectionChunks[2]?.Value, Is.EqualTo(0x33));

    var injectedStream = new MemoryStream();
    var injWriter = new SchemaBinaryWriter();
    injWriter.WriteUInt32(1); // HeaderVersion (0..3); MainDataStart = 4
    injWriter.WriteByte(0xFE); // Reserved (4)
    injWriter.WriteByte(2); // count (5)
    injWriter.WriteUInt32(10); // chunk0 at 4 + 10 = 14
    injWriter.WriteUInt32(0); // chunk1 = null
    injWriter.WriteByte(0x7A); // byte at 14
    await injWriter.CompleteAndCopyToAsync(injectedStream);
    injectedStream.Position = 0;

    using var injBr = new SchemaBinaryReader(injectedStream);
    var injRead = injBr.ReadNew<InjectedBaseReadFile>();
    Assert.That(injRead.MainDataStart, Is.EqualTo(4L));
    Assert.That(injRead.ChildTable.Chunks.Length, Is.EqualTo(2));
    Assert.That(injRead.ChildTable.Chunks[0]?.Value, Is.EqualTo(0x7A));
    Assert.That(injRead.ChildTable.Chunks[1], Is.Null);
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Bodies")]
  public sealed partial class BaseDeferredRoot : IBinarySerializable {
    public uint Magic { get; set; } = 0x53454354;

    [WPointerTo(nameof(FirstBody), BaseDeferred = "Bodies")]
    public uint FirstBodyInSectionOffset { get; private set; }

    [WPointerTo(nameof(SecondBody), BaseDeferred = "Bodies")]
    public uint SecondBodyInSectionOffset { get; private set; }

    [ElementCount(IntegerType.Byte)]
    [PointersToElements(IntegerType.UInt32, BaseDeferred = "Bodies")]
    [WDeferTo("Bodies")]
    public byte[] ExtraValues { get; set; } = [];

    [WDeferTo("Bodies")]
    public uint FirstBody { get; set; }

    [WDeferTo("Bodies")]
    public uint SecondBody { get; set; }

    public InnerShadowedSection ChildShadow { get; } = new();
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Bodies")]
  public sealed partial class InnerShadowedSection : IBinarySerializable {
    [WPointerTo(nameof(InnerVal), BaseDeferred = "Bodies")]
    public uint InnerRelOffset { get; private set; }

    public uint Padding { get; set; } = 0xCCCCCCCC;

    [WDeferTo("Bodies")]
    public uint InnerVal { get; set; } = 0xDDDDDDDD;
  }

  [Test]
  public async Task TestBaseDeferredAndNestedShadowedSection() {
    var root = new BaseDeferredRoot {
        ExtraValues = [0x10, 0x20],
        FirstBody = 0x11223344,
        SecondBody = 0x55667788,
    };

    var bw = new SchemaBinaryWriter();
    root.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var magic = br.ReadUInt32();
    var firstOff = br.ReadUInt32();
    var secondOff = br.ReadUInt32();
    var extraCount = br.ReadByte();
    var extraOff0 = br.ReadUInt32();
    var extraOff1 = br.ReadUInt32();
    var childInnerOff = br.ReadUInt32();

    Assert.That(magic, Is.EqualTo(0x53454354u));
    Assert.That(extraCount, Is.EqualTo(2));
    Assert.That(extraOff0, Is.EqualTo(0u));
    Assert.That(extraOff1, Is.EqualTo(1u));
    Assert.That(firstOff, Is.EqualTo(2u));
    Assert.That(secondOff, Is.EqualTo(6u));
    Assert.That(childInnerOff, Is.EqualTo(0u));
  }

  [BinarySchema]
  public sealed partial class SelfRelativeContainer : IBinaryConvertible {
    public uint Magic { get; set; } = 0x53454C46;

    [WPointerToOrNull(nameof(First), nullValue: 0, SelfRelative = true)]
    public int FirstOffset { get; private set; }

    [WPointerToOrNull(nameof(Missing), nullValue: 0, SelfRelative = true)]
    public int MissingOffset { get; private set; }

    [ElementCount(IntegerType.Byte)]
    [PointersToElementsOrNull(
        IntegerType.Int32,
        nullValue: -1,
        SelfRelative = true)]
    public ChunkByte?[] Items { get; set; } = [];

    [RAtPointerOrNull(nameof(FirstOffset), nullValue: 0, SelfRelative = true)]
    public ChunkByte? First { get; set; }

    [RAtPointerOrNull(nameof(MissingOffset), nullValue: 0, SelfRelative = true)]
    public ChunkByte? Missing { get; set; }
  }

  [Test]
  public async Task TestSelfRelativePointersAndNullSentinelsRoundTrip() {
    var src = new SelfRelativeContainer {
        Items = [
            new ChunkByte { Value = 0x41 },
            null,
            new ChunkByte { Value = 0x42 },
        ],
        First = new ChunkByte { Value = 0x99 },
        Missing = null,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SelfRelativeContainer>();

    Assert.That(dst.FirstOffset, Is.EqualTo(23));
    Assert.That(dst.MissingOffset, Is.EqualTo(0));
    Assert.That(dst.First?.Value, Is.EqualTo(0x99));
    Assert.That(dst.Missing, Is.Null);
    Assert.That(dst.Items.Length, Is.EqualTo(3));
    Assert.That(dst.Items[0]?.Value, Is.EqualTo(0x41));
    Assert.That(dst.Items[1], Is.Null);
    Assert.That(dst.Items[2]?.Value, Is.EqualTo(0x42));
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Pool")]
  public sealed partial class SharedDagRoot : IBinaryConvertible {
    public SharedHolder HolderA { get; } = new();
    public SharedHolder HolderB { get; } = new();

    [ElementCount(IntegerType.Byte)]
    [PointersToElementsOrNull(IntegerType.UInt32)]
    [SharedReference]
    [WDeferTo("Pool")]
    public SharedNode?[] NodeTable { get; set; } = [];

    [PointersToElementsOrNull(IntegerType.UInt32)]
    [SharedReference]
    [NullTerminated]
    [WDeferTo("Pool")]
    public string?[] Labels { get; } = new string?[4];
  }

  [BinarySchema]
  public sealed partial class SharedHolder : IBinaryConvertible {
    [WPointerToOrNull(nameof(Node))]
    public uint NodeOffset { get; private set; }

    [RAtPointerOrNull(nameof(NodeOffset))]
    [SharedReference]
    [WDeferTo("Pool")]
    public SharedNode? Node { get; set; }
  }

  [BinarySchema]
  public sealed partial class SharedNode : IBinaryConvertible {
    public uint Marker { get; set; } = 0x4E4F4445; // "NODE"
    public byte Tag { get; set; }
  }

  [Test]
  public async Task TestSharedContainersAndStringsDeduplicateOnWriteAndRead() {
    var sharedA = new SharedNode { Tag = 0xAA };
    var sharedB = new SharedNode { Tag = 0xBB };
    var sharedLabel = "shared_label";
    var distinctLabel = "other_label";

    var root = new SharedDagRoot {
        HolderA = { Node = sharedA },
        HolderB = { Node = sharedA },
        NodeTable = [sharedA, null, sharedB, sharedA],
        Labels = {
            [0] = sharedLabel,
            [1] = null,
            [2] = sharedLabel,
            [3] = distinctLabel,
        },
    };

    var bw = new SchemaBinaryWriter();
    root.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    var markerCount = 0;
    for (var i = 0; i <= bytes.Length - 4; ++i) {
      if (bytes[i] == 0x45 &&
          bytes[i + 1] == 0x44 &&
          bytes[i + 2] == 0x4F &&
          bytes[i + 3] == 0x4E) {
        markerCount++;
      }
    }

    Assert.That(markerCount, Is.EqualTo(2));

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var readBack = br.ReadNew<SharedDagRoot>();

    Assert.That(readBack.HolderA.NodeOffset, Is.EqualTo(readBack.HolderB.NodeOffset));
    Assert.That(readBack.HolderA.Node, Is.Not.Null);
    Assert.That(
        object.ReferenceEquals(readBack.HolderA.Node, readBack.HolderB.Node),
        Is.True);
    Assert.That(
        object.ReferenceEquals(readBack.HolderA.Node, readBack.NodeTable[0]),
        Is.True);
    Assert.That(readBack.NodeTable[1], Is.Null);
    Assert.That(readBack.NodeTable[2]?.Tag, Is.EqualTo(0xBB));
    Assert.That(
        object.ReferenceEquals(readBack.HolderA.Node, readBack.NodeTable[2]),
        Is.False);
    Assert.That(
        object.ReferenceEquals(readBack.HolderA.Node, readBack.NodeTable[3]),
        Is.True);

    Assert.That(
        object.ReferenceEquals(readBack.Labels[0], readBack.Labels[2]),
        Is.True);
    Assert.That(readBack.Labels[0], Is.EqualTo("shared_label"));
    Assert.That(readBack.Labels[1], Is.Null);
    Assert.That(readBack.Labels[3], Is.EqualTo("other_label"));
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("pool")]
  public partial class AlignedQueuedSharedRoot : IBinaryConvertible {
    public byte HeaderTag { get; set; } = 1;

    [WPointerTo(nameof(First))]
    public uint FirstPtr { get; private set; }

    [WPointerTo(nameof(Second))]
    public uint SecondPtr { get; private set; }

    [RAtPointer(nameof(FirstPtr))]
    [SharedReference]
    [WDeferTo("pool")]
    [AlignStart(4)]
    public SharedPayload First { get; set; } = new();

    [RAtPointer(nameof(SecondPtr))]
    [SharedReference]
    [WDeferTo("pool")]
    [AlignStart(4)]
    public SharedPayload Second { get; set; } = new();

    [BinarySchema]
    public partial class SharedPayload : IBinaryConvertible {
      public ushort Value { get; set; }
    }
  }

  [Test]
  public async Task TestDeferredSharedMemberWithPreAlignmentRoundTrips() {
    var shared = new AlignedQueuedSharedRoot.SharedPayload { Value = 0x5678 };
    var root = new AlignedQueuedSharedRoot {
        HeaderTag = 1,
        First = shared,
        Second = shared,
    };

    var bw = new SchemaBinaryWriter();
    root.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var parsed = br.ReadNew<AlignedQueuedSharedRoot>();
    Assert.That(parsed.FirstPtr, Is.EqualTo(parsed.SecondPtr));
    // 1 byte tag + 8 bytes ptrs = 9 -> AlignStart(4) = 12
    Assert.That(parsed.FirstPtr, Is.EqualTo(12u));
    Assert.That(object.ReferenceEquals(parsed.First, parsed.Second), Is.True);
    Assert.That(parsed.First.Value, Is.EqualTo(0x5678));
  }

  public interface IAddressResolver : ISchemaPointerResolver<ulong> { }

  public sealed class IdentityTableResolver : ISchemaPointerResolver<ulong> {
    public byte[] Data { get; set; } = [];

    public bool TryOpenReaderAt(ulong address, out IBinaryReader? reader) {
      if (address >= (ulong) this.Data.Length) {
        reader = null;
        return false;
      }

      reader = new SchemaBinaryReader(
          new MemoryStream(this.Data, (int) address, this.Data.Length - (int) address));
      return true;
    }
  }

  [BinarySchema]
  public sealed partial class IndexedRecord : IBinaryDeserializable {
    public uint Id { get; set; }
    public uint Value { get; set; }
  }

  [BinarySchema]
  public sealed partial class IndexedTableRoot : IBinaryDeserializable {
    public ulong TableOffset { get; set; }

    public byte EntryIndex { get; set; }

    // Stride inferred from IndexedRecord.SCHEMA_SIZE = 8
    [RAtPointer(nameof(TableOffset), Index = nameof(EntryIndex))]
    public IndexedRecord InferredEntry { get; set; } = new();

    public ulong NullableBase { get; set; }

    [RAtPointerOrNull(nameof(NullableBase), nullValue: 0, Index = nameof(EntryIndex), Stride = 8)]
    public uint? NullableEntry { get; set; }

    [RAtPointer(16, FromEnd = true, Index = nameof(EntryIndex), Stride = 8)]
    public uint FromEndConstEntry { get; set; }

    [schema.binary.attributes.Ignore]
    public IdentityTableResolver Resolver { get; } = new();

    [RAtPointer(nameof(TableOffset), Resolver = nameof(Resolver), Index = nameof(EntryIndex), Stride = 8)]
    public uint ResolvedEntry { get; set; }

    [ElementCount(2u)]
    public IndexedChildElement[] Elements { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class IndexedChildElement : IBinaryDeserializable, IIndexed {
    public byte Tag { get; set; }

    [RAtPointer(17, Index = nameof(Index), Stride = 8)]
    public uint ElementId { get; set; }

    [schema.binary.attributes.Ignore]
    public int Index { get; set; }
  }

  [BinarySchema]
  public sealed partial class ReadNewIndexedRecord : IBinaryDeserializable {
    public uint TableOffset { get; init; }
    public byte Index { get; init; }

    [RAtPointer(nameof(TableOffset), Index = nameof(Index), Stride = 4)]
    public uint Selected { get; init; }
  }

  [Test]
  public void TestIndexedRAtPointerInferredStrideFromEndResolverOrNullAndIIndexed() {
    // Build a 35-byte buffer:
    //  0..7:   TableOffset (ulong) = 19
    //  8:      EntryIndex (byte)   = 1
    //  9..16:  NullableBase (ulong) = 0 (must stay null, NOT 0 + 1*8 = 8!)
    //  17:     Elements[0].Tag = 11
    //  18:     Elements[1].Tag = 22
    //  19..26: Record[0] (Id=100, Val=1000)
    //  27..34: Record[1] (Id=200, Val=2000)
    //  FromEnd = 16 -> br.Length - 16 = 35 - 16 = 19 -> + 1 * 8 = 27 -> Record[1].Id = 200
    var raw = new byte[35];
    BitConverter.TryWriteBytes(raw.AsSpan(0, 8), 19UL);  // TableOffset = 19
    raw[8] = 1;                                           // EntryIndex = 1
    BitConverter.TryWriteBytes(raw.AsSpan(9, 8), 0UL);   // NullableBase = 0 (null)
    raw[17] = 11;                                         // Elements[0].Tag
    raw[18] = 22;                                         // Elements[1].Tag
    BitConverter.TryWriteBytes(raw.AsSpan(19, 4), 100u); // Record[0].Id
    BitConverter.TryWriteBytes(raw.AsSpan(23, 4), 1000u);// Record[0].Val
    BitConverter.TryWriteBytes(raw.AsSpan(27, 4), 200u); // Record[1].Id
    BitConverter.TryWriteBytes(raw.AsSpan(31, 4), 2000u);// Record[1].Val

    var dst = new IndexedTableRoot();
    dst.Resolver.Data = raw;
    using (var br = new SchemaBinaryReader(new MemoryStream(raw))) {
      dst.Read(br);
    }
    Assert.That(dst.InferredEntry.Id, Is.EqualTo(200u));
    Assert.That(dst.InferredEntry.Value, Is.EqualTo(2000u));
    Assert.That(dst.NullableEntry, Is.Null);
    Assert.That(dst.FromEndConstEntry, Is.EqualTo(200u));
    Assert.That(dst.ResolvedEntry, Is.EqualTo(200u));
    Assert.That(dst.Elements[0].Tag, Is.EqualTo(11));
    Assert.That(dst.Elements[1].Tag, Is.EqualTo(22));
    Assert.That(dst.Elements[0].ElementId, Is.EqualTo(BitConverter.ToUInt32(raw, 17)));
    Assert.That(dst.Elements[1].ElementId, Is.EqualTo(BitConverter.ToUInt32(raw, 25)));

    // Non-null NullableBase = 19 -> 19 + 1 * 8 = 27 -> 200u
    BitConverter.TryWriteBytes(raw.AsSpan(9, 8), 19UL);
    var dst2 = new IndexedTableRoot();
    dst2.Resolver.Data = raw;
    using (var br2 = new SchemaBinaryReader(new MemoryStream(raw))) {
      dst2.Read(br2);
    }
    Assert.That(dst2.NullableEntry, Is.EqualTo(200u));

    // ReadNew indexed test: bytes 0..3 TableOffset = 4, byte 4 Index = 1, bytes 8..11 = 0xDEADBEEF
    var rnRaw = new byte[12];
    BitConverter.TryWriteBytes(rnRaw.AsSpan(0, 4), 4u);
    rnRaw[4] = 1;
    BitConverter.TryWriteBytes(rnRaw.AsSpan(8, 4), 0xDEADBEEFu);
    using var br3 = new SchemaBinaryReader(new MemoryStream(rnRaw));
    var dst3 = ReadNewIndexedRecord.ReadNew(br3);
    Assert.That(dst3.Selected, Is.EqualTo(0xDEADBEEFu));
  }

  [BinarySchema]
  [BasePositionScope]
  [WEmitDeferredAtEnd("data", Align = 4)]
  public sealed partial class DynamicOriginAndZeroResolvedPacket : IBinaryConvertible {
    [schema.binary.attributes.Ignore]
    public uint ComputedOrigin => this.RamBase;

    public uint RamBase { get; set; }

    [WPointerToOrNull(nameof(First), PointerOriginMember = nameof(ComputedOrigin), NullValue = 0)]
    public uint FirstPtr { get; private set; }

    [WPointerToOrNull(nameof(Second), PointerOriginMember = nameof(RamBase), OffsetBias = 2, NullValue = 0xFFFFFFFF)]
    public uint SecondPtr { get; private set; }

    [WPointerTo(nameof(Footer), BaseLabel = "mid")]
    public uint FooterRelToMid { get; private set; }

    [RAtPointerOrNull(nameof(FirstPtr), 0, PointerOriginMember = nameof(ComputedOrigin), NullIfZeroResolved = true)]
    [WDeferTo("data")]
    public uint? First { get; set; }

    // Note OffsetBias = 2: when raw SecondPtr == RamBase (resolved 0 before bias), NullIfZeroResolved must treat as null!
    [RAtPointerOrNull(nameof(SecondPtr), 0xFFFFFFFF, PointerOriginMember = nameof(RamBase), OffsetBias = 2, NullIfZeroResolved = true)]
    [WDeferTo("data")]
    public uint? Second { get; set; }

    [WMarkLabel("mid")]
    public ushort Mid { get; set; }

    public ushort Footer { get; set; }
  }

  [BinarySchema]
  public sealed partial class ParallelOriginAndNullZeroTable : IBinaryConvertible {
    public uint BaseAddr { get; set; }

    [WElementCountOf(nameof(Values))]
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [PointersToElementsOrNull(IntegerType.UInt32, 0xFFFFFFFF, PointerOriginMember = nameof(BaseAddr), NullIfZeroResolved = true)]
    public uint?[] Values { get; set; } = [];
  }

  [Test]
  public async Task TestPointerOriginMemberAndNullIfZeroResolvedRoundTrip() {
    var src = new DynamicOriginAndZeroResolvedPacket {
        RamBase = 0x8000_0000,
        First = 0x11223344,
        Second = 0x55667788,
        Mid = 0xAABB,
        Footer = 0xCCDD,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<DynamicOriginAndZeroResolvedPacket>();
    Assert.That(dst.RamBase, Is.EqualTo(0x8000_0000u));
    Assert.That(dst.First, Is.EqualTo(0x11223344u));
    Assert.That(dst.Second, Is.EqualTo(0x55667788u));
    Assert.That(dst.Mid, Is.EqualTo((ushort) 0xAABB));
    Assert.That(dst.Footer, Is.EqualTo((ushort) 0xCCDD));
    // Verify wire pointer was emitted with + RamBase!
    Assert.That(BitConverter.ToUInt32(bytes, 4), Is.GreaterThan(0x8000_0000u));
    // Verify FooterRelToMid = 2
    Assert.That(BitConverter.ToUInt32(bytes, 12), Is.EqualTo(2u));

    // Verify NullIfZeroResolved: craft raw buffer where FirstPtr == RamBase (resolved=0) and SecondPtr == RamBase (resolved=0 BEFORE bias)
    var crafted = new byte[bytes.Length];
    bytes.CopyTo(crafted, 0);
    BitConverter.TryWriteBytes(crafted.AsSpan(4, 4), 0x8000_0000u); // raw - origin == 0 -> null!
    BitConverter.TryWriteBytes(crafted.AsSpan(8, 4), 0x8000_0000u); // raw - origin == 0 BEFORE bias -> null!
    using var brNull = new SchemaBinaryReader(new MemoryStream(crafted));
    var nullDst = brNull.ReadNew<DynamicOriginAndZeroResolvedPacket>();
    Assert.That(nullDst.First, Is.Null);
    Assert.That(nullDst.Second, Is.Null);

    // Parallel table round-trip + NullIfZeroResolved check
    var tblSrc = new ParallelOriginAndNullZeroTable {
        BaseAddr = 0x1000,
        Values = [null, 0xCAFEBABEu, 0x12345678u],
    };
    var tblBw = new SchemaBinaryWriter();
    tblSrc.Write(tblBw);
    var tblBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(tblBw);
    using var tblBr = new SchemaBinaryReader(new MemoryStream(tblBytes));
    var tblDst = tblBr.ReadNew<ParallelOriginAndNullZeroTable>();
    Assert.That(tblDst.Values, Is.EqualTo(new uint?[] { null, 0xCAFEBABEu, 0x12345678u }));

    // Patch second pointer (at offset 9) to BaseAddr (0x1000 -> resolved 0) -> NullIfZeroResolved reads null!
    BitConverter.TryWriteBytes(tblBytes.AsSpan(9, 4), 0x1000u);
    using var tblBrZero = new SchemaBinaryReader(new MemoryStream(tblBytes));
    var tblZero = tblBrZero.ReadNew<ParallelOriginAndNullZeroTable>();
    Assert.That(tblZero.Values[0], Is.Null);
    Assert.That(tblZero.Values[1], Is.Null);
    Assert.That(tblZero.Values[2], Is.EqualTo(0x12345678u));
  }
}
