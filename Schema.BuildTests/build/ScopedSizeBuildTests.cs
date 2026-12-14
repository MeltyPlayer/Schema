using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class ScopedSizeBuildTests {
  [BinarySchema]
  public sealed partial class StreamTailPayload : IBinaryConvertible {
    public ushort Kind { get; set; }

    [RUntilEof]
    public byte[] Tail { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ImmediateSizedPacket : IBinaryConvertible {
    [WPointerTo(nameof(Trailer))]
    public uint TrailerOffset { get; private set; }

    [ScopedSize(IntegerType.UInt32)]
    public StreamTailPayload Payload { get; } = new();

    [RAtPointer(nameof(TrailerOffset))]
    public uint Trailer { get; set; }
  }

  [BinarySchema]
  public sealed partial class SizeOffsetPacket : IBinaryConvertible {
    [ScopedSize(IntegerType.UInt32, includedHeaderBytes: 4)]
    public StreamTailPayload Payload { get; } = new();

    public byte Trailer { get; set; }
  }

  public interface ISizedSectionBody : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class MeshBody : ISizedSectionBody {
    public uint VertexCount { get; set; }

    [RUntilEof]
    public byte[] RawBytes { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class SizedUnionChunk : IBinaryConvertible {
    [CharCount(4)]
    public string Magic { get; private set; } = "";

    [WSizeOfMember(nameof(Body))]
    public uint Size { get; private set; }

    [RScopedSize(nameof(Size))]
    [SwitchOn(nameof(Magic))]
    [SwitchCase("MESH", typeof(MeshBody))]
    public ISizedSectionBody Body { get; set; } = new MeshBody();

    public byte EndMarker { get; set; }
  }

  [BinarySchema]
  public sealed partial class PartialReadInner : IBinaryConvertible {
    public ushort Value { get; set; }
  }

  [BinarySchema]
  public sealed partial class ConstSizedEnvelope : IBinaryConvertible {
    [ScopedSize(6)]
    public PartialReadInner Header { get; } = new();

    public uint Trailer { get; set; }
  }

  [Test]
  public async Task TestImmediateScopedSizeRoundTripsWithEndOfStreamAndPointer() {
    var src = new ImmediateSizedPacket {
        Payload = {
            Kind = 0x1234,
            Tail = [10, 20, 30],
        },
        Trailer = 0xCAFEBABE,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 4 (TrailerOffset) + 4 (immediate payload size = 5) + 5 (Payload) + 4 (Trailer) = 17
    Assert.AreEqual(17, bytes.Length);
    // Immediate size written at offset 4 should equal 5
    Assert.AreEqual(5, bytes[4]);
    // Trailer offset at offset 0 should equal 13
    Assert.AreEqual(13, bytes[0]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<ImmediateSizedPacket>();

    Assert.AreEqual(13u, dst.TrailerOffset);
    Assert.AreEqual(0x1234, dst.Payload.Kind);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 30 }, dst.Payload.Tail);
    Assert.AreEqual(0xCAFEBABEu, dst.Trailer);
  }

  [Test]
  public async Task TestImmediateScopedSizeWithSizeOffsetRoundTrips() {
    var src = new SizeOffsetPacket {
        Payload = {
            Kind = 7,
            Tail = [1, 2],
        },
        Trailer = 0x99,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Payload is 4 bytes; with includedHeaderBytes=4 the serialized uint stores 4 + 4 = 8.
    Assert.AreEqual(9, bytes.Length);
    Assert.AreEqual(8, bytes[0]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SizeOffsetPacket>();

    Assert.AreEqual(7, dst.Payload.Kind);
    CollectionAssert.AreEqual(new byte[] { 1, 2 }, dst.Payload.Tail);
    Assert.AreEqual(0x99, dst.Trailer);
  }

  [Test]
  public async Task TestOtherMemberScopedSizeWithSwitchOnUnionRoundTrips() {
    var src = new SizedUnionChunk {
        Body = new MeshBody {
            VertexCount = 42,
            RawBytes = [5, 6, 7],
        },
        EndMarker = 0x7F,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 4 (Magic) + 4 (Size = 7) + 7 (MeshBody) + 1 (EndMarker) = 16
    Assert.AreEqual(16, bytes.Length);
    Assert.AreEqual(7, bytes[4]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SizedUnionChunk>();

    Assert.AreEqual("MESH", dst.Magic);
    Assert.AreEqual(7u, dst.Size);
    Assert.IsInstanceOf<MeshBody>(dst.Body);
    var mesh = (MeshBody) dst.Body;
    Assert.AreEqual(42u, mesh.VertexCount);
    CollectionAssert.AreEqual(new byte[] { 5, 6, 7 }, mesh.RawBytes);
    Assert.AreEqual(0x7F, dst.EndMarker);
  }

  [Test]
  public void TestConstScopedSizeAdvancesPastRemainderOnRead() {
    // 6-byte fixed scoped read window (only first 2 bytes read by PartialReadInner), then uint trailer
    byte[] data = [
        0x34, 0x12, // PartialReadInner.Value = 0x1234
        0xAA, 0xBB, 0xCC, 0xDD, // 4 unused padding bytes inside the 6-byte window
        0x78, 0x56, 0x34, 0x12, // Trailer = 0x12345678
    ];

    using var br = new SchemaBinaryReader(new MemoryStream(data));
    var dst = br.ReadNew<ConstSizedEnvelope>();

    Assert.AreEqual(0x1234, dst.Header.Value);
    Assert.AreEqual(0x12345678u, dst.Trailer);
  }

  [BinarySchema]
  [BasePositionScope]
  [Endianness(Endianness.BigEndian)]
  public sealed partial class NestedLocalBigEndianEnvelope : IBinaryConvertible {
    [WPointerTo(nameof(OuterTrailer))]
    public uint OuterTrailerOffset { get; private set; }

    [ScopedSize(IntegerType.UInt32)]
    public ImmediateSizedPacket Nested { get; } = new();

    [RAtPointer(nameof(OuterTrailerOffset))]
    public ushort OuterTrailer { get; set; }
  }

  [Test]
  public async Task TestNestedScopedSizePreservesPositionScopeAndEndianness() {
    var src = new NestedLocalBigEndianEnvelope {
        Nested = {
            Payload = {
                Kind = 0x1122,
                Tail = [7, 8],
            },
            Trailer = 0x33445566,
        },
        OuterTrailer = 0x7788,
    };

    var bw = new SchemaBinaryWriter();
    bw.WriteUInt32(0xAABBCCDD); // prefix 4 bytes to verify [BasePositionScope]
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 4 (prefix) + [4 (OuterTrailerOffset) + 4 (Nested size=16) + 16 (Nested) + 2 (OuterTrailer)] = 30 bytes
    Assert.AreEqual(30, bytes.Length);
    // BigEndian OuterTrailerOffset relative to container start (offset 4) = 24
    Assert.AreEqual(0, bytes[4]);
    Assert.AreEqual(0, bytes[5]);
    Assert.AreEqual(0, bytes[6]);
    Assert.AreEqual(24, bytes[7]);
    // BigEndian immediate size of Nested = 16
    Assert.AreEqual(0, bytes[8]);
    Assert.AreEqual(0, bytes[9]);
    Assert.AreEqual(0, bytes[10]);
    Assert.AreEqual(16, bytes[11]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(0xAABBCCDDu, br.ReadUInt32());
    var dst = br.ReadNew<NestedLocalBigEndianEnvelope>();
    Assert.AreEqual(24u, dst.OuterTrailerOffset);
    Assert.AreEqual(0x1122, dst.Nested.Payload.Kind);
    CollectionAssert.AreEqual(new byte[] { 7, 8 }, dst.Nested.Payload.Tail);
    Assert.AreEqual(0x33445566u, dst.Nested.Trailer);
    Assert.AreEqual(0x7788, dst.OuterTrailer);
  }

  [BinarySchema]
  public partial class ConstSizePaddedContainer : IBinaryConvertible {
    [ScopedSize(8)]
    public InnerData Data { get; } = new();

    public ushort Trailer { get; set; }

    [BinarySchema]
    public partial class InnerData : IBinaryConvertible {
      [RUntilEof]
      public byte[] Bytes { get; set; } = [];
    }
  }

  [Test]
  public async Task TestConstSizePadsRemainingBytesOnWrite() {
    var src = new ConstSizePaddedContainer {
        Data = { Bytes = [1, 2, 3] },
        Trailer = 0x1234,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        new byte[] { 1, 2, 3, 0, 0, 0, 0, 0, 0x34, 0x12 },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<ConstSizePaddedContainer>();
    CollectionAssert.AreEqual(
        new byte[] { 1, 2, 3, 0, 0, 0, 0, 0 },
        dst.Data.Bytes);
    Assert.AreEqual(0x1234, dst.Trailer);
  }

  [BinarySchema]
  [BasePositionScope]
  [WEmitDeferredAtEnd("Data")]
  [AlignEnd(4)]
  public partial class ScopedChunkContainer : IBinaryConvertible {
    public uint Magic { get; set; }

    [WSizeOfBasePositionScope(IncludedHeaderBytes = -8)]
    public uint BodyByteLength { get; private set; }

    public NestedScopedBlock Nested { get; } = new();

    [WDeferTo("Data")]
    [NullTerminated]
    public string TrailingLabel { get; set; } = "";
  }

  [BinarySchema]
  [BasePositionScope]
  public partial class NestedScopedBlock : IBinaryConvertible {
    [WSizeOfBasePositionScope]
    public uint BlockSize { get; private set; }

    public byte Value { get; set; }
  }

  [Test]
  public async Task TestWSizeOfBasePositionScopeNestedAndDeferredQueueRoundTrip() {
    var src = new ScopedChunkContainer {
        Magic = 0x4B4E4843,
        Nested = { Value = 0x7A },
        TrailingLabel = "hi",
    };

    var bw = new SchemaBinaryWriter();
    bw.WriteUInt32(0x11223344); // 4-byte outer prefix
    src.Write(bw);
    bw.WriteUInt16(0x9988); // 2-byte suffix outside scope
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Outer chunk starts at byte 4:
    // Magic (4) + BodyByteLength (4) + Nested (BlockSize=5: 4+1) + "hi\0" (3) = 16 -> AlignEnd(4) keeps 16
    // BodyByteLength = 16 - 8 = 8
    // Nested.BlockSize = 5
    Assert.AreEqual(4 + 16 + 2, bytes.Length);
    Assert.AreEqual(8u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8, 4)));
    Assert.AreEqual(5u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12, 4)));

    using var br = new SchemaBinaryReader(bytes);
    Assert.AreEqual(0x11223344u, br.ReadUInt32());
    var dst = br.ReadNew<ScopedChunkContainer>();
    Assert.AreEqual(8u, dst.BodyByteLength);
    Assert.AreEqual(5u, dst.Nested.BlockSize);
    Assert.AreEqual(0x7A, dst.Nested.Value);
    Assert.AreEqual("hi", dst.TrailingLabel);
    Assert.AreEqual(0x9988, br.ReadUInt16());
  }
}

