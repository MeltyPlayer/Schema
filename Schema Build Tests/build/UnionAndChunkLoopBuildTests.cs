using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

namespace build;

public partial class UnionAndChunkLoopBuildTests {
  public enum PayloadKind : byte {
    NONE = 0,
    INT32 = 1,
    STRING = 2,
    VEC3 = 3,
    PAIR = 4,
  }

  [BinarySchema]
  public partial class PairPayload : IBinaryConvertible {
    public short Left { get; set; }
    public short Right { get; set; }

    public override bool Equals(object? obj)
      => obj is PairPayload other && this.Left == other.Left && this.Right == other.Right;

    public override int GetHashCode() => (this.Left, this.Right).GetHashCode();
  }

  [BinarySchema]
  public partial class MixedUnionPacket : IBinaryConvertible {
    public PayloadKind Kind { get; private set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(PayloadKind.NONE, null)]
    [SwitchCase(PayloadKind.INT32, typeof(int))]
    [SwitchCase(PayloadKind.STRING, typeof(string))]
    [SwitchCase(PayloadKind.VEC3, typeof(Vector3))]
    [SwitchCase(PayloadKind.PAIR, typeof(PairPayload))]
    public object? Value { get; set; }
  }

  [BinarySchema]
  public partial class InlineTagStreamPacket : IBinaryConvertible {
    [SwitchOnElements(typeof(PayloadKind), EndTag = PayloadKind.NONE)]
    [SwitchCase(PayloadKind.INT32, typeof(int))]
    [SwitchCase(PayloadKind.STRING, typeof(string))]
    [SwitchCase(PayloadKind.VEC3, typeof(Vector3))]
    [SwitchCase(PayloadKind.PAIR, typeof(PairPayload))]
    public List<object> Items { get; } = [];
  }

  [BinarySchema]
  public partial class SizedInlineChunkStream : IBinaryConvertible {
    [SwitchOnElements(
        typeof(string),
        TagCharCount = 4,
        SizeType = IntegerType.UInt32,
        EndTag = "IEND",
        EndTagIncludesSize = true)]
    [SwitchCase("PAIR", typeof(PairPayload))]
    [SwitchCase("NUM ", typeof(int))]
    [SwitchDefault(null)]
    public List<object> Chunks { get; } = [];
  }

  [BinarySchema]
  [Chunks]
  public partial class RiffLikeDocument : IBinaryConvertible {
    [StringEncoding(TextEncoding.Ascii)]
    [CharCount(4)]
    public string Magic { get; set; } = "DOC1";

    [ChunkCase("HEAD")]
    public PairPayload? Header { get; set; }

    [ChunkCase("DATA")]
    public List<PairPayload> DataBlocks { get; } = [];

    [ChunkCase("NOTE")]
    [NullTerminated]
    public string? Note { get; set; }
  }

  [BinarySchema]
  [Chunks(IntegerType.Byte, SizeType = IntegerType.UInt16, Align = 2, EndTag = (byte) 0)]
  public partial class AlignedByteTagChunks : IBinaryConvertible {
    [ChunkCase((byte) 1)]
    public byte? Flags { get; set; }

    [ChunkCase((byte) 2)]
    public PairPayload? Pair { get; set; }
  }

  [Test]
  public async Task TestMixedPrimitiveKnownStructStringUnionRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new MixedUnionPacket { Value = null });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new MixedUnionPacket { Value = -123456 });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new MixedUnionPacket { Value = "hello union" });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new MixedUnionPacket { Value = new Vector3(1.5f, 2.5f, -3.5f) });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new MixedUnionPacket { Value = new PairPayload { Left = 10, Right = -20 } });
  }

  [Test]
  public async Task TestSwitchOnElementsHeterogeneousSequenceRoundTrip() {
    var src = new InlineTagStreamPacket();
    src.Items.Add(42);
    src.Items.Add("tag-str");
    src.Items.Add(new Vector3(1, 2, 3));
    src.Items.Add(new PairPayload { Left = 7, Right = 9 });
    await BinarySchemaAssert.WritesAndReadsIdentically(src);
  }

  [Test]
  public async Task TestSizedSwitchOnElementsSkipsUnknownChunk() {
    var src = new SizedInlineChunkStream();
    src.Chunks.Add(new PairPayload { Left = 3, Right = 4 });
    src.Chunks.Add(99);
    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    // Manually insert an unknown "SKIP" chunk (payload 5 bytes) between PAIR and NUM
    var bw = new SchemaBinaryWriter();
    bw.WriteStringWithExactCharCount("PAIR", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(11);
    bw.WriteInt16(22);

    bw.WriteStringWithExactCharCount("SKIP", 4);
    bw.WriteUInt32(5);
    bw.WriteBytes([0xDE, 0xAD, 0xBE, 0xEF, 0x01]);

    bw.WriteStringWithExactCharCount("NUM ", 4);
    bw.WriteUInt32(4);
    bw.WriteInt32(777);

    bw.WriteStringWithExactCharCount("IEND", 4);
    bw.WriteUInt32(0);

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    using var br = new SchemaBinaryReader(ms.ToArray());
    var dst = br.ReadNew<SizedInlineChunkStream>();
    Assert.AreEqual(2, dst.Chunks.Count);
    Assert.AreEqual(new PairPayload { Left = 11, Right = 22 }, dst.Chunks[0]);
    Assert.AreEqual(777, dst.Chunks[1]);
  }

  [Test]
  public async Task TestChunkLoopReadWriteAndSkipUnknown() {
    var src = new RiffLikeDocument {
        Magic = "DOC1",
        Header = new PairPayload { Left = 1, Right = 2 },
        Note = "hello chunk",
    };
    src.DataBlocks.Add(new PairPayload { Left = 10, Right = 20 });
    src.DataBlocks.Add(new PairPayload { Left = 30, Right = 40 });
    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    // Manually encode chunks in reverse order with an unknown "UNKN" chunk in the middle
    var bw = new SchemaBinaryWriter();
    bw.WriteStringWithExactCharCount("DOC1", 4);

    bw.WriteStringWithExactCharCount("DATA", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(5);
    bw.WriteInt16(6);

    bw.WriteStringWithExactCharCount("UNKN", 4);
    bw.WriteUInt32(3);
    bw.WriteBytes([1, 2, 3]);

    bw.WriteStringWithExactCharCount("HEAD", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(99);
    bw.WriteInt16(100);

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    using var br = new SchemaBinaryReader(ms.ToArray());
    var dst = br.ReadNew<RiffLikeDocument>();
    Assert.AreEqual("DOC1", dst.Magic);
    Assert.AreEqual(new PairPayload { Left = 99, Right = 100 }, dst.Header);
    Assert.AreEqual(1, dst.DataBlocks.Count);
    Assert.AreEqual(new PairPayload { Left = 5, Right = 6 }, dst.DataBlocks[0]);
    Assert.IsNull(dst.Note);
  }

  [Test]
  public async Task TestAlignedByteTagChunkLoopRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new AlignedByteTagChunks {
            Flags = 0x5A,
            Pair = new PairPayload { Left = 3, Right = 7 },
        });
  }
}

