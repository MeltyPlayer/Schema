#nullable enable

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
    [WDeferWithin("Data")]
    public ChunkByte FirstChunk { get; set; } = new();

    [ElementCount(SchemaIntegerType.Byte)]
    [PointersToElementsOrNull(
        SchemaIntegerType.UInt32,
        nullValue: 0,
        Base = nameof(MainDataStart))]
    [WDeferWithin("Data")]
    public ChunkByte?[] SectionChunks { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ChunkByte : IBinaryConvertible {
    public byte Value { get; set; }
  }

  [BinarySchema]
  [ProvideFromContext(typeof(IWorldOffsets))]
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
    [InjectIntoContext]
    private IWorldOffsets offsets_ = null!;

    [ElementCount(SchemaIntegerType.Byte)]
    [RPointersToElementsOrNull(
        SchemaIntegerType.UInt32,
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
  public sealed partial class BaseQueueRoot : IBinarySerializable {
    public uint Magic { get; set; } = 0x53454354;

    [WPointerTo(nameof(FirstBody), BaseQueue = "Bodies")]
    public uint FirstBodyInSectionOffset { get; private set; }

    [WPointerTo(nameof(SecondBody), BaseQueue = "Bodies")]
    public uint SecondBodyInSectionOffset { get; private set; }

    [ElementCount(SchemaIntegerType.Byte)]
    [PointersToElements(SchemaIntegerType.UInt32, BaseQueue = "Bodies")]
    [WDeferWithin("Bodies")]
    public byte[] ExtraValues { get; set; } = [];

    [WDeferWithin("Bodies")]
    public uint FirstBody { get; set; }

    [WDeferWithin("Bodies")]
    public uint SecondBody { get; set; }

    public InnerShadowedSection ChildShadow { get; } = new();
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Bodies")]
  public sealed partial class InnerShadowedSection : IBinarySerializable {
    [WPointerTo(nameof(InnerVal), BaseQueue = "Bodies")]
    public uint InnerRelOffset { get; private set; }

    public uint Padding { get; set; } = 0xCCCCCCCC;

    [WDeferWithin("Bodies")]
    public uint InnerVal { get; set; } = 0xDDDDDDDD;
  }

  [Test]
  public async Task TestBaseQueueAndNestedShadowedSection() {
    var root = new BaseQueueRoot {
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

    [ElementCount(SchemaIntegerType.Byte)]
    [PointersToElementsOrNull(
        SchemaIntegerType.Int32,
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

    [ElementCount(SchemaIntegerType.Byte)]
    [PointersToElementsOrNull(SchemaIntegerType.UInt32)]
    [SharedReference]
    [WDeferWithin("Pool")]
    public SharedNode?[] NodeTable { get; set; } = [];

    [PointersToElementsOrNull(SchemaIntegerType.UInt32)]
    [SharedReference]
    [NullTerminated]
    [WDeferWithin("Pool")]
    public string?[] Labels { get; } = new string?[4];
  }

  [BinarySchema]
  public sealed partial class SharedHolder : IBinaryConvertible {
    [WPointerToOrNull(nameof(Node))]
    public uint NodeOffset { get; private set; }

    [RAtPointerOrNull(nameof(NodeOffset))]
    [SharedReference]
    [WDeferWithin("Pool")]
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
    [WDeferWithin("pool")]
    [AlignStart(4)]
    public SharedPayload First { get; set; } = new();

    [RAtPointer(nameof(SecondPtr))]
    [SharedReference]
    [WDeferWithin("pool")]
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
}
