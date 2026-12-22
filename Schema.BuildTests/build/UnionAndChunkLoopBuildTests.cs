using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    public partial PairPayload? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<PairPayload> DataBlocks { get; }

    [ChunkCase("NOTE")]
    [NullTerminated]
    public partial string? Note { get; }
  }

  [BinarySchema]
  [Chunks(IntegerType.Byte, SizeType = IntegerType.UInt16, Align = 2, EndTag = (byte) 0)]
  public partial class AlignedByteTagChunks : IBinaryConvertible {
    [ChunkCase((byte) 1)]
    public partial byte? Flags { get; }

    [ChunkCase((byte) 2)]
    public partial PairPayload? Pair { get; }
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
    var src = new RiffLikeDocument { Magic = "DOC1" };
    src.SetHeader(new PairPayload { Left = 1, Right = 2 });
    src.SetNote("hello chunk");
    src.AddDataBlocks(new PairPayload { Left = 10, Right = 20 });
    src.AddDataBlocks(new PairPayload { Left = 30, Right = 40 });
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
    Assert.AreEqual(2, dst.Chunks.Count);
    Assert.AreEqual("DATA", dst.Chunks[0].Tag);
    Assert.AreEqual("HEAD", dst.Chunks[1].Tag);
  }

  [Test]
  public async Task TestAlignedByteTagChunkLoopRoundTrip() {
    var src = new AlignedByteTagChunks();
    src.AddChunk((byte) 0x5A);
    src.AddChunk(new PairPayload { Left = 3, Right = 7 });
    await BinarySchemaAssert.WritesAndReadsIdentically(src);
  }

  public interface ICustomChunkPayload : IBinaryConvertible {
    int KindMarker { get; }
  }

  [BinarySchema]
  public partial class BlockPayloadA : ICustomChunkPayload {
    public int Value { get; set; }
    [schema.binary.attributes.Ignore]
    public int KindMarker => 1;
  }

  [BinarySchema]
  public partial class BlockPayloadB : ICustomChunkPayload {
    public short Value { get; set; }
    [schema.binary.attributes.Ignore]
    public int KindMarker => 2;
  }

  public enum CustomBlockTag : uint {
    ONE = 1,
    TWO = 2,
    THREE = 3,
  }

  [BinarySchema]
  [Chunks<CustomBlockTag>(IntegerType.UInt32)]
  public partial class InferredInterfaceDoc : IBinaryConvertible {
    [ChunkCase(CustomBlockTag.ONE)]
    public partial BlockPayloadA? First { get; }

    [ChunkCase(CustomBlockTag.TWO)]
    public partial IReadOnlyList<BlockPayloadB> Seconds { get; }

    [ChunkCase(CustomBlockTag.THREE)]
    public partial BlockPayloadB? SharedSecond { get; }
  }

  [BinarySchema]
  [Chunks<byte>(IntegerType.UInt16)]
  public partial struct StructChunksDoc : IBinaryConvertible {
    [ChunkCase((byte) 10)]
    public partial int? Scalar { get; }

    [ChunkCase((byte) 20)]
    public partial IReadOnlyList<PairPayload> Items { get; }
  }

  [BinarySchema]
  [Chunks]
  public partial class ReadNewHeaderChunksDoc(uint headerMagic)
      : IBinaryDeserializable<ReadNewHeaderChunksDoc> {
    public uint HeaderMagic { get; } = headerMagic;

    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<PairPayload> Items { get; }
  }

  [BinarySchema]
  [Chunks]
  public partial class PlainDeserializeOnlyChunksDoc : IBinaryDeserializable {
    [ChunkCase("HEAD")]
    public PairPayload? Header { get; set; }

    [ChunkCase("DATA")]
    public List<PairPayload> DataBlocks { get; } = [];
  }

  [BinarySchema]
  [Chunks(PreserveOrder = true)]
  public partial class OrderedDeserializeOnlyChunksDoc : IBinaryDeserializable {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<PairPayload> DataBlocks { get; }
  }

  [Test]
  public async Task TestInterleavedChunkOrderPreservationAndMutators() {
    var doc = new RiffLikeDocument { Magic = "DOC1" };
    var p1 = new PairPayload { Left = 1, Right = 2 };
    var p2 = new PairPayload { Left = 3, Right = 4 };
    var p3 = new PairPayload { Left = 5, Right = 6 };
    doc.AddDataBlocks(p1);
    doc.SetHeader(p2);
    doc.AddDataBlocks(p3);
    doc.AddDataBlocks(p1);
    doc.SetNote("tail");

    // Replacing singleton updates its existing slot in-place (index 1, after first DATA).
    var replacedHeader = new PairPayload { Left = 9, Right = 10 };
    doc.SetHeader(replacedHeader);
    CollectionAssert.AreEqual(
        new[] { "DATA", "HEAD", "DATA", "DATA", "NOTE" },
        doc.Chunks.Select(c => c.Tag).ToArray());
    Assert.AreSame(replacedHeader, doc.Chunks[1].Value);

    await BinarySchemaAssert.WritesAndReadsIdentically(doc);

    // MoveChunk and RemoveChunkAt keep Chunks and typed IReadOnlyList in sync,
    // even with duplicate object references.
    doc.MoveChunk(3, 0);
    CollectionAssert.AreEqual(
        new[] { "DATA", "DATA", "HEAD", "DATA", "NOTE" },
        doc.Chunks.Select(c => c.Tag).ToArray());
    Assert.AreEqual(3, doc.DataBlocks.Count);
    Assert.AreSame(p1, doc.DataBlocks[0]);
    Assert.AreSame(p1, doc.DataBlocks[1]);
    Assert.AreSame(p3, doc.DataBlocks[2]);

    doc.RemoveChunkAt(1);
    Assert.AreEqual(2, doc.DataBlocks.Count);
    Assert.AreSame(p1, doc.DataBlocks[0]);
    Assert.AreSame(p3, doc.DataBlocks[1]);

    // Removing singleton via Set*(null) removes it cleanly from Chunks.
    doc.SetHeader(null);
    Assert.IsNull(doc.Header);
    CollectionAssert.AreEqual(
        new[] { "DATA", "DATA", "NOTE" },
        doc.Chunks.Select(c => c.Tag).ToArray());

    // Duplicate singleton tag during Read updates slot in-place.
    var bw = new SchemaBinaryWriter();
    bw.WriteStringWithExactCharCount("DOC1", 4);
    bw.WriteStringWithExactCharCount("HEAD", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(11);
    bw.WriteInt16(12);
    bw.WriteStringWithExactCharCount("DATA", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(13);
    bw.WriteInt16(14);
    bw.WriteStringWithExactCharCount("HEAD", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(21);
    bw.WriteInt16(22);

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    using var br = new SchemaBinaryReader(ms.ToArray());
    var dupRead = br.ReadNew<RiffLikeDocument>();
    CollectionAssert.AreEqual(
        new[] { "HEAD", "DATA" },
        dupRead.Chunks.Select(c => c.Tag).ToArray());
    Assert.AreEqual(new PairPayload { Left = 21, Right = 22 }, dupRead.Header);
  }

  [Test]
  public async Task TestNonGenericUiIChunksAndInferredInterface() {
    var doc = new InferredInterfaceDoc();
    Assert.IsInstanceOf<IChunks<CustomBlockTag, ICustomChunkPayload>>(doc);

    IChunks uiChunks = doc;
    Assert.AreEqual(typeof(CustomBlockTag), uiChunks.ChunkTagType);
    Assert.AreEqual(typeof(ICustomChunkPayload), uiChunks.ChunkValueType);
    Assert.AreEqual(3, uiChunks.ChunkDescriptors.Count);
    Assert.AreEqual("First", uiChunks.ChunkDescriptors[0].MemberName);
    Assert.IsFalse(uiChunks.ChunkDescriptors[0].IsRepeatable);
    Assert.IsTrue(uiChunks.ChunkDescriptors[1].IsRepeatable);

    // First has a unique payload type -> 1-arg AddChunk works.
    doc.AddChunk(new BlockPayloadA { Value = 42 });
    // Shared type BlockPayloadB must use per-member mutator or 2-arg AddChunk(tag, val).
    uiChunks.AddChunk(CustomBlockTag.TWO, new BlockPayloadB { Value = 7 });
    doc.SetSharedSecond(new BlockPayloadB { Value = 9 });
    Assert.AreEqual(3, uiChunks.Chunks.Count);
    Assert.AreEqual(CustomBlockTag.ONE, uiChunks.Chunks[0].Tag);

    await BinarySchemaAssert.WritesAndReadsIdentically(doc);

    Assert.Throws<ArgumentException>(() => doc.AddChunk(CustomBlockTag.ONE, new BlockPayloadB()));
    Assert.Throws<ArgumentOutOfRangeException>(() => doc.AddChunk((CustomBlockTag) 99, new BlockPayloadA()));
    Assert.Throws<ArgumentException>(() => uiChunks.AddChunk("WRONG_TAG", new BlockPayloadA()));
    Assert.Throws<ArgumentException>(() => uiChunks.AddChunk(CustomBlockTag.ONE, "WRONG_VAL"));

    var copy = new InferredInterfaceDoc();
    ((IChunks) copy).AddChunks(uiChunks.Chunks);
    Assert.AreEqual(3, copy.Chunks.Count);

    copy.ClearChunks();
    Assert.AreEqual(0, copy.Chunks.Count);
    Assert.IsNull(copy.First);
    Assert.AreEqual(0, copy.Seconds.Count);
    Assert.IsNull(copy.SharedSecond);
  }

  [Test]
  public async Task TestStructReadNewAndDeserializeOnlyOrderedModes() {
    StructChunksDoc emptyStruct = default;
    Assert.AreEqual(0, emptyStruct.Chunks.Count);
    Assert.AreEqual(0, emptyStruct.Items.Count);
    emptyStruct.ClearChunks();

    emptyStruct.AddItems(new PairPayload { Left = 4, Right = 5 });
    emptyStruct.SetScalar(123);
    Assert.AreEqual(2, emptyStruct.Chunks.Count);
    Assert.AreEqual(123, emptyStruct.Chunks[1].Value);
    await BinarySchemaAssert.WritesAndReadsIdentically(emptyStruct);

    // ReadNew primary constructor + ordered chunks
    var bw = new SchemaBinaryWriter();
    bw.WriteUInt32(0xCAFEBABE);
    bw.WriteStringWithExactCharCount("DATA", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(1);
    bw.WriteInt16(2);
    bw.WriteStringWithExactCharCount("HEAD", 4);
    bw.WriteUInt32(4);
    bw.WriteInt16(3);
    bw.WriteInt16(4);

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    using (var br = new SchemaBinaryReader(bytes)) {
      var readNewDoc = ReadNewHeaderChunksDoc.ReadNew(br);
      Assert.AreEqual(0xCAFEBABEu, readNewDoc.HeaderMagic);
      CollectionAssert.AreEqual(
          new[] { "DATA", "HEAD" },
          readNewDoc.Chunks.Select(c => c.Tag).ToArray());
      Assert.AreEqual(new PairPayload { Left = 3, Right = 4 }, readNewDoc.Header);
      Assert.AreEqual(1, readNewDoc.Items.Count);
    }

    // Plain IBinaryDeserializable-only vs PreserveOrder = true
    var bw2 = new SchemaBinaryWriter();
    bw2.WriteStringWithExactCharCount("DATA", 4);
    bw2.WriteUInt32(4);
    bw2.WriteInt16(8);
    bw2.WriteInt16(9);
    bw2.WriteStringWithExactCharCount("HEAD", 4);
    bw2.WriteUInt32(4);
    bw2.WriteInt16(10);
    bw2.WriteInt16(11);
    using var ms2 = new MemoryStream();
    bw2.CompleteAndCopyTo(ms2);
    var deserBytes = ms2.ToArray();

    using (var br = new SchemaBinaryReader(deserBytes)) {
      var plain = br.ReadNew<PlainDeserializeOnlyChunksDoc>();
      Assert.IsFalse(plain is IChunks);
      Assert.AreEqual(1, plain.DataBlocks.Count);
      Assert.AreEqual(new PairPayload { Left = 10, Right = 11 }, plain.Header);
    }

    using (var br = new SchemaBinaryReader(deserBytes)) {
      var ordered = br.ReadNew<OrderedDeserializeOnlyChunksDoc>();
      Assert.IsInstanceOf<IChunks<string, PairPayload>>(ordered);
      CollectionAssert.AreEqual(
          new[] { "DATA", "HEAD" },
          ordered.Chunks.Select(c => c.Tag).ToArray());
    }
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4, EndTag = "IEND")]
  public partial class ByteArrayDefaultChunksDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkDefault]
    public partial IReadOnlyList<byte[]> Unknowns { get; }
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4)]
  public partial class ChunkEntryDefaultChunksDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkDefault]
    public partial IReadOnlyList<ChunkEntry<string, byte[]>> Unknowns { get; }
  }

  [BinarySchema]
  public partial class CustomUnknownPayload : IBinaryConvertible {
    [RUntilEof]
    public byte[] Data { get; set; } = [];
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4)]
  public partial class SingletonDefaultChunksDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkDefault]
    public partial byte[]? ExtraUnknown { get; }
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4)]
  public partial class DeserializeOnlyWithDefaultDoc : IBinaryDeserializable {
    [ChunkCase("HEAD")]
    public PairPayload? Header { get; set; }

    [ChunkDefault]
    public List<ChunkEntry<string, byte[]>> Unknowns { get; } = [];
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4)]
  public partial class CustomContainerDefaultDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkDefault]
    public partial IReadOnlyList<CustomUnknownPayload> Unknowns { get; }
  }

  [Test]
  public async Task TestChunkDefaultRoundTripsAndMutations() {
    // 1. Raw byte[] ChunkDefault preserves unknown tags & interleaved positions.
    var doc = new ByteArrayDefaultChunksDoc();
    doc.AddUnknowns("UNK1", [1, 2, 3]);
    doc.SetHeader(new PairPayload { Left = 10, Right = 20 });
    doc.AddChunk("UNK2", new byte[] { 4, 5 });

    Assert.Throws<ArgumentException>(() => doc.AddUnknowns("HEAD", [9]));
    Assert.Throws<ArgumentException>(() => doc.AddUnknowns("IEND", [9]));
    Assert.Throws<ArgumentException>(() => doc.AddChunk("IEND", new byte[] { 9 }));

    IChunks ui = doc;
    Assert.AreEqual(2, ui.ChunkDescriptors.Count);
    Assert.IsFalse(ui.ChunkDescriptors[0].IsDefault);
    Assert.IsTrue(ui.ChunkDescriptors[1].IsDefault);
    Assert.IsNull(ui.ChunkDescriptors[1].Tag);

    await BinarySchemaAssert.WritesAndReadsIdentically(doc);

    doc.MoveChunk(2, 0);
    CollectionAssert.AreEqual(
        new[] { "UNK2", "UNK1", "HEAD" },
        doc.Chunks.Select(c => c.Tag).ToArray());
    CollectionAssert.AreEqual(new byte[] { 4, 5 }, doc.Unknowns[0]);
    CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, doc.Unknowns[1]);

    doc.RemoveChunkAt(0);
    Assert.AreEqual(1, doc.Unknowns.Count);
    CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, doc.Unknowns[0]);

    // 2. ChunkEntry<TTag, byte[]> on both IChunks and plain deserialize-only.
    var entryDoc = new ChunkEntryDefaultChunksDoc();
    entryDoc.AddChunk(new ChunkEntry<string, byte[]>("FOO ", [7, 8, 9]));
    entryDoc.SetHeader(new PairPayload { Left = 1, Right = 2 });
    entryDoc.AddUnknowns("BAR ", [10]);
    await BinarySchemaAssert.WritesAndReadsIdentically(entryDoc);

    using (var ms = new MemoryStream()) {
      var bw = new SchemaBinaryWriter();
      entryDoc.Write(bw);
      bw.CompleteAndCopyTo(ms);
      using var br = new SchemaBinaryReader(ms.ToArray());
      var plain = br.ReadNew<DeserializeOnlyWithDefaultDoc>();
      Assert.AreEqual(2, plain.Unknowns.Count);
      Assert.AreEqual("FOO ", plain.Unknowns[0].Tag);
      CollectionAssert.AreEqual(new byte[] { 7, 8, 9 }, plain.Unknowns[0].Value);
      Assert.AreEqual("BAR ", plain.Unknowns[1].Tag);
    }

    // 3. Singleton ChunkDefault in-place overwrite & Clear.
    var singletonDoc = new SingletonDefaultChunksDoc();
    singletonDoc.SetExtraUnknown("AAAA", [1, 2]);
    singletonDoc.SetHeader(new PairPayload { Left = 3, Right = 4 });
    singletonDoc.SetExtraUnknown("BBBB", [5, 6, 7]);
    CollectionAssert.AreEqual(
        new[] { "BBBB", "HEAD" },
        singletonDoc.Chunks.Select(c => c.Tag).ToArray());
    await BinarySchemaAssert.WritesAndReadsIdentically(singletonDoc);
    singletonDoc.ClearExtraUnknown();
    Assert.IsNull(singletonDoc.ExtraUnknown);
    Assert.AreEqual(1, singletonDoc.Chunks.Count);

    // 4. Custom container [ChunkDefault].
    var customDoc = new CustomContainerDefaultDoc();
    customDoc.AddUnknowns("CUST", new CustomUnknownPayload { Data = [11, 22, 33] });
    customDoc.SetHeader(new PairPayload { Left = 8, Right = 9 });
    await BinarySchemaAssert.WritesAndReadsIdentically(customDoc);
  }

  [BinarySchema]
  [Chunks<string>]
  public partial class GenericStringChunksDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<PairPayload> Items { get; }
  }

  [BinarySchema]
  [Chunks<string, PairPayload>]
  public partial class GenericTwoArgStringChunksDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<PairPayload> Items { get; }
  }

  [BinarySchema]
  [Chunks]
  public partial struct StringStructChunksDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<PairPayload> Items { get; }
  }

  [Test]
  public async Task TestGenericStringChunksDefaultFourCharTagsAndStructAddChunks() {
    var doc1 = new GenericStringChunksDoc();
    doc1.SetHeader(new PairPayload { Left = 1, Right = 2 });
    doc1.AddItems(new PairPayload { Left = 3, Right = 4 });
    await BinarySchemaAssert.WritesAndReadsIdentically(doc1);

    var doc2 = new GenericTwoArgStringChunksDoc();
    doc2.SetHeader(new PairPayload { Left = 5, Right = 6 });
    await BinarySchemaAssert.WritesAndReadsIdentically(doc2);

    IChunks boxedStruct = new StringStructChunksDoc();
    boxedStruct.AddChunks([
        new ChunkEntry<object, object>("HEAD", new PairPayload { Left = 7, Right = 8 }),
        new ChunkEntry<object, object>("DATA", new PairPayload { Left = 9, Right = 10 }),
    ]);
    var unboxed = (StringStructChunksDoc) boxedStruct;
    Assert.IsNotNull(unboxed.Header);
    Assert.AreEqual(1, unboxed.Items.Count);
    Assert.AreEqual(9, unboxed.Items[0].Left);
    await BinarySchemaAssert.WritesAndReadsIdentically(unboxed);
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4, ReverseBytes = true)]
  public partial class ReversedChunksDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkDefault]
    public partial IReadOnlyList<ChunkEntry<string, byte[]>> Unknowns { get; }
  }

  [Test]
  public async Task TestReversedChunksRoundTripAndWireOrder() {
    var src = new ReversedChunksDoc();
    src.SetHeader(new PairPayload { Left = 3, Right = 7 });
    src.AddUnknowns("TEST", [0xAA, 0xBB]);

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // "HEAD" written as "DAEH", "TEST" written as "TSET"
    CollectionAssert.AreEqual(
        new byte[] { (byte) 'D', (byte) 'A', (byte) 'E', (byte) 'H' },
        bytes[..4]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<ReversedChunksDoc>();
    Assert.AreEqual(new PairPayload { Left = 3, Right = 7 }, dst.Header);
    Assert.AreEqual(1, dst.Unknowns.Count);
    Assert.AreEqual("TEST", dst.Unknowns[0].Tag);
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB }, dst.Unknowns[0].Value);
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4, EndTag = "END!", Align = 4)]
  public partial class OrderedConvertibleEndTagAlignDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial PairPayload? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<PairPayload> Items { get; }
  }

  public sealed class ChunkDiContext(int offset) {
    public int Offset { get; } = offset;
  }

  [BinarySchema]
  public partial class DiChunkPayload([InjectFromContext] ChunkDiContext ctx) : IBinaryConvertible {
    public int Raw { get; set; }
    [schema.binary.attributes.Ignore]
    public int Effective => this.Raw + ctx.Offset;
  }

  [BinarySchema]
  [Chunks(IntegerType.UInt32)]
  public partial class DiChunkContainer : IBinaryConvertible {
    [schema.binary.attributes.Ignore]
    [ProvideToContext]
    public ChunkDiContext Ctx => new(100);

    [ChunkCase(1u)]
    public partial DiChunkPayload? Payload { get; }
  }

  public sealed class IdentityChunkTx : IStreamTransform {
    public void Decode(ReadOnlySpan<byte> src, System.Buffers.IBufferWriter<byte> dst) {
      var span = dst.GetSpan(src.Length);
      src.CopyTo(span);
      dst.Advance(src.Length);
    }

    public void Encode(ReadOnlySpan<byte> src, System.Buffers.IBufferWriter<byte> dst) {
      var span = dst.GetSpan(src.Length);
      src.CopyTo(span);
      dst.Advance(src.Length);
    }
  }

  [BinarySchema]
  [StreamTransform<IdentityChunkTx>]
  [Chunks(IntegerType.UInt32)]
  public partial record ReadNewTransformedChunksDoc(int Version) : IBinaryConvertible<ReadNewTransformedChunksDoc> {
    [ChunkCase(1u)]
    public partial PairPayload? First { get; }
  }

  [Test]
  public async Task TestOrderedEndTagAlignDiPayloadAndTransformedReadNewChunks() {
    var src = new OrderedConvertibleEndTagAlignDoc();
    src.AddItems(new PairPayload { Left = 1, Right = 2 });
    src.AddItems(new PairPayload { Left = 3, Right = 4 });
    var dst = await BinarySchemaAssert.WritesAndReadsIdentically(src);
    Assert.IsNull(dst.Header);
    Assert.AreEqual(2, dst.Items.Count);
    Assert.AreEqual(3, dst.Items[1].Left);

    src.SetHeader(new PairPayload { Left = 9, Right = 8 });
    var dst2 = await BinarySchemaAssert.WritesAndReadsIdentically(src);
    Assert.AreEqual(9, dst2.Header?.Left);

    var diDoc = new DiChunkContainer();
    diDoc.SetPayload(new DiChunkPayload(new ChunkDiContext(100)) { Raw = 42 });
    var diRead = await BinarySchemaAssert.WritesAndReadsIdentically(diDoc);
    Assert.AreEqual(142, diRead.Payload?.Effective);

    var txDoc = new ReadNewTransformedChunksDoc(7);
    txDoc.SetFirst(new PairPayload { Left = 11, Right = 22 });
    using var bw = new SchemaBinaryWriter();
    txDoc.Write(bw);
    var raw = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(raw);
    var txRead = ReadNewTransformedChunksDoc.ReadNew(br);
    Assert.AreEqual(11, txRead.First?.Left);
  }
}

