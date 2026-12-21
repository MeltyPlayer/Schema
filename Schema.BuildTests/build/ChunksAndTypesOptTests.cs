using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types.color;
using schema.binary.types.data;

namespace build;

internal partial class ChunksAndTypesOptTests {
  [BinarySchema]
  public partial class TagLeaf : IBinaryConvertible {
    public uint Value { get; set; }
  }

  [BinarySchema]
  [Chunks<string>(IntegerType.UInt32, TagCharCount = 4, Align = 4, EndTag = "END ", EndTagIncludesSize = true)]
  public partial class OrderedSingleListDoc : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial TagLeaf? Header { get; }

    [ChunkCase("AB")]
    public partial IReadOnlyList<TagLeaf> ShortTags { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<TagLeaf> Items { get; }

    [ChunkDefault]
    public partial IReadOnlyList<ChunkEntry<string, byte[]>> Unknowns { get; }
  }

  [BinarySchema]
  [Chunks<string>(IntegerType.UInt16, TagCharCount = 8)]
  public partial struct StructOrderedChunkDoc : IBinaryConvertible {
    [ChunkCase("LONGNAME")]
    public partial TagLeaf? First { get; }

    [ChunkCase("SHORT")]
    public partial IReadOnlyList<TagLeaf> Repeat { get; }
  }

  [BinarySchema]
  public partial class InlineStringSwitchPacket : IBinaryConvertible {
    [SwitchOnElements<string>(EndTag = "STOP", TagCharCount = 4)]
    [SwitchCase("LEAF", typeof(TagLeaf))]
    [SwitchCase("Z", null)]
    public List<TagLeaf?> Elements { get; } = [];
  }

  [Test]
  public async Task TestSingleListChunksViewsSyncAcrossMutationsAndShortAsciiTags() {
    var doc = new OrderedSingleListDoc();
    var itemsView = doc.Items;
    var shortView = doc.ShortTags;
    var unkView = doc.Unknowns;

    Assert.That(itemsView.Count, Is.EqualTo(0));
    Assert.That(shortView.Count, Is.EqualTo(0));
    Assert.That(unkView.Count, Is.EqualTo(0));

    doc.AddItems(new TagLeaf { Value = 10 });
    doc.SetHeader(new TagLeaf { Value = 1 });
    doc.AddShortTags(new TagLeaf { Value = 22 });
    doc.AddUnknowns("UNKN", [0xDE, 0xAD]);
    doc.AddItems(new TagLeaf { Value = 20 });

    Assert.That(itemsView.Count, Is.EqualTo(2));
    Assert.That(itemsView[0].Value, Is.EqualTo(10u));
    Assert.That(itemsView[1].Value, Is.EqualTo(20u));
    Assert.That(shortView.Count, Is.EqualTo(1));
    Assert.That(shortView[0].Value, Is.EqualTo(22u));
    Assert.That(unkView.Count, Is.EqualTo(1));
    Assert.That(unkView[0].Tag, Is.EqualTo("UNKN"));
    CollectionAssert.AreEqual(new byte[] { 0xDE, 0xAD }, unkView[0].Value);

    doc.MoveChunk(4, 0);
    Assert.That(itemsView.Count, Is.EqualTo(2));
    Assert.That(itemsView[0].Value, Is.EqualTo(20u));
    Assert.That(itemsView[1].Value, Is.EqualTo(10u));

    doc.RemoveChunkAt(1);
    Assert.That(itemsView.Count, Is.EqualTo(1));
    Assert.That(itemsView[0].Value, Is.EqualTo(20u));

    await BinarySchemaAssert.WritesAndReadsIdentically(doc);

    using var bw = new SchemaBinaryWriter();
    doc.Write(bw);
    var raw = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(raw);
    var decoded = br.ReadNew<OrderedSingleListDoc>();

    Assert.That(decoded.Header?.Value, Is.EqualTo(1u));
    Assert.That(decoded.ShortTags.Count, Is.EqualTo(1));
    Assert.That(decoded.ShortTags[0].Value, Is.EqualTo(22u));
    Assert.That(decoded.Items.Count, Is.EqualTo(1));
    Assert.That(decoded.Items[0].Value, Is.EqualTo(20u));
    Assert.That(decoded.Unknowns.Count, Is.EqualTo(1));
    CollectionAssert.AreEqual(new byte[] { 0xDE, 0xAD }, decoded.Unknowns[0].Value);

    decoded.ClearChunks();
    Assert.That(decoded.Header, Is.Null);
    Assert.That(decoded.Items.Count, Is.EqualTo(0));
    Assert.That(decoded.Unknowns.Count, Is.EqualTo(0));
  }

  [Test]
  public async Task TestStructOrderedChunksCachesObjectListAndPacked64BitTags() {
    var empty = default(StructOrderedChunkDoc);
    Assert.That(empty.Chunks.Count, Is.EqualTo(0));
    Assert.That(empty.Repeat.Count, Is.EqualTo(0));
    Assert.That(((IChunks) empty).Chunks.Count, Is.EqualTo(0));

    var s = new StructOrderedChunkDoc();
    s.SetFirst(new TagLeaf { Value = 0x11223344 });
    s.AddRepeat(new TagLeaf { Value = 7 });
    s.AddRepeat(new TagLeaf { Value = 8 });

    IChunks boxed = s;
    Assert.That(ReferenceEquals(boxed.Chunks, boxed.Chunks), Is.True);
    Assert.That(boxed.Chunks.Count, Is.EqualTo(3));

    var boxedTags = new System.Collections.Generic.List<object>();
    foreach (var entry in boxed.Chunks) {
      boxedTags.Add(entry.Tag);
    }
    Assert.That(boxedTags.Count, Is.EqualTo(3));

    if (s.Repeat is ChunkFilteredList<string, object, TagLeaf> filteredList) {
      var sum = 0u;
      foreach (var item in filteredList) {
        sum += item.Value;
      }
      Assert.That(sum, Is.EqualTo(15u));
    }
    if (boxed.Chunks is ChunkEntryObjectList<string, object> objList) {
      var objCount = 0;
      foreach (var _ in objList) {
        objCount++;
      }
      Assert.That(objCount, Is.EqualTo(3));
    }
    int[] seqA = [1, 2, 3];
    int[] seqB = [1, 2, 3];
    schema.util.asserts.Asserts.Equal(seqA, seqB);
    schema.util.asserts.Asserts.Equal((System.ReadOnlySpan<int>) seqA, seqB);
    schema.util.asserts.Asserts.AllEqual(5, 5, 5);
    schema.util.asserts.Asserts.AllEqual((System.ReadOnlySpan<int>) [7, 7, 7]);

    using var bw = new SchemaBinaryWriter();
    s.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(bytes);
    var decoded = br.ReadNew<StructOrderedChunkDoc>();

    Assert.That(decoded.First?.Value, Is.EqualTo(0x11223344u));
    Assert.That(decoded.Repeat.Count, Is.EqualTo(2));
    Assert.That(decoded.Repeat[0].Value, Is.EqualTo(7u));
    Assert.That(decoded.Repeat[1].Value, Is.EqualTo(8u));
  }

  [Test]
  public async Task TestSwitchOnElementsPackedAsciiAndUnknownThrowsUnpackedTag() {
    var packet = new InlineStringSwitchPacket();
    packet.Elements.Add(new TagLeaf { Value = 42 });
    packet.Elements.Add(null);
    packet.Elements.Add(new TagLeaf { Value = 99 });

    await BinarySchemaAssert.WritesAndReadsIdentically(packet);

    using var br = new SchemaBinaryReader("BAD!"u8.ToArray());
    var ex = Assert.Throws<InvalidOperationException>(() => _ = br.ReadNew<InlineStringSwitchPacket>());
    Assert.That(ex!.Message, Does.Contain("BAD!"));
  }

  [BinarySchema]
  [Magic("M16!")]
  public partial class Magic16Chunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 2)]
    public ushort Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 2)]
    public TagLeaf Data { get; set; } = new();
  }

  [BinarySchema]
  [Magic("M32!")]
  public partial class Magic32Chunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 4)]
    public uint Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 4)]
    public TagLeaf Data { get; set; } = new();
  }

  [BinarySchema]
  [Magic("M64!")]
  public partial class Magic64Chunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    public ulong Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 8)]
    public TagLeaf Data { get; set; } = new();
  }

  [BinarySchema]
  public partial class Sized16Chunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data))]
    public ushort Size { get; set; }

    [RScopedSize(nameof(Size))]
    public TagLeaf Data { get; set; } = new();
  }

  [BinarySchema]
  public partial class Sized32Chunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 4)]
    public uint Size { get; set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 4)]
    public TagLeaf Data { get; set; } = new();
  }

  [BinarySchema]
  public partial class Sized64Chunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data))]
    public ulong Size { get; set; }

    [RScopedSize(nameof(Size))]
    public TagLeaf Data { get; set; } = new();
  }

  [BinarySchema]
  public partial class RawBytePayload : IBinaryConvertible {
    [RUntilEof]
    public byte[] Bytes { get; set; } = [];
  }

  [BinarySchema]
  public partial class RawMagicChunk : IBinaryConvertible {
    public FourCc Magic { get; set; }

    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 4)]
    public uint Size { get; private set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 4)]
    public RawBytePayload Data { get; set; } = new();
  }

  [Test]
  public async Task TestSchemaTypesZeroClosureChunksFourCcAndColorBitFields() {
    var magic16 = new Magic16Chunk { Data = new TagLeaf { Value = 1 } };
    var magic32 = new Magic32Chunk { Data = new TagLeaf { Value = 2 } };
    var magic64 = new Magic64Chunk { Data = new TagLeaf { Value = 3 } };
    var sized16 = new Sized16Chunk { Data = new TagLeaf { Value = 4 } };
    var sized32 = new Sized32Chunk { Data = new TagLeaf { Value = 5 } };
    var sized64 = new Sized64Chunk { Data = new TagLeaf { Value = 6 } };
    var unknown = new RawMagicChunk {
        Magic = new FourCc("UNK!"),
        Data = new RawBytePayload { Bytes = [1, 2, 3, 4] },
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(magic16);
    await BinarySchemaAssert.WritesAndReadsIdentically(magic32);
    await BinarySchemaAssert.WritesAndReadsIdentically(magic64);
    await BinarySchemaAssert.WritesAndReadsIdentically(sized16);
    await BinarySchemaAssert.WritesAndReadsIdentically(sized32);
    await BinarySchemaAssert.WritesAndReadsIdentically(sized64);

    // Explicitly test RawMagicChunk & Sized32Chunk with IncludedHeaderBytes > 0
    using (var bwUnk = new SchemaBinaryWriter()) {
      unknown.Write(bwUnk);
      var unkBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwUnk);
      using var brUnk = new SchemaBinaryReader(unkBytes);
      var decodedUnk = new RawMagicChunk();
      decodedUnk.Read(brUnk);
      Assert.That(decodedUnk.Magic, Is.EqualTo(unknown.Magic));
      Assert.That(decodedUnk.Size, Is.EqualTo(8u));
      CollectionAssert.AreEqual(unknown.Data.Bytes, decodedUnk.Data.Bytes);
      Assert.That(brUnk.Eof, Is.True);
    }

    using (var bwSz = new SchemaBinaryWriter()) {
      var sized32Hdr = new Sized32Chunk { Data = new TagLeaf { Value = 77 } };
      sized32Hdr.Write(bwSz);
      var szBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwSz);
      using var brSz = new SchemaBinaryReader(szBytes);
      var decodedSz = new Sized32Chunk();
      decodedSz.Read(brSz);
      Assert.That(decodedSz.Size, Is.EqualTo(8u));
      Assert.That(decodedSz.Data.Value, Is.EqualTo(77u));
      Assert.That(brSz.Eof, Is.True);
    }

    Assert.That(new FourCc("RIFF").ToAsciiString(), Is.EqualTo("RIFF"));

    Assert.That(new Rgb565(31, 63, 31).RawValue, Is.EqualTo((ushort) 0xFFFF));
    Assert.That(new Rgb565(1, 2, 3), Is.EqualTo(new Rgb565 { R = 1, G = 2, B = 3 }));

    Assert.That(new Rgba5551(31, 0, 1, 1), Is.EqualTo(new Rgba5551 { R = 31, G = 0, B = 1, A = 1 }));
    Assert.That(new Rgba4444(15, 2, 3, 4), Is.EqualTo(new Rgba4444 { R = 15, G = 2, B = 3, A = 4 }));
    Assert.That(new Rgba1010102(1023, 512, 1, 2), Is.EqualTo(new Rgba1010102 { R = 1023, G = 512, B = 1, A = 2 }));

    using var badBr = new SchemaBinaryReader([0x4D, 0x33, 0x32, 0x21, 0, 0, 0, 0]);
    var badChunk = new Magic32Chunk();
    Assert.Catch<Exception>(() => badChunk.Read(badBr));
  }

  [BinarySchema]
  [Chunks<uint>(IntegerType.UInt32)]
  public partial class FormattedChunkCasesDoc : IBinaryConvertible {
    public IntegerType DynWidth { get; set; } = IntegerType.UInt16;

    [ChunkCase(1u)]
    [NumberFormat(NumberType.Half)]
    public partial float? HalfScalar { get; }

    [ChunkCase(2u)]
    [FixedPoint(1, 7, 8)]
    public partial float? FixedScalar { get; }

    [ChunkCase(3u)]
    [NumberFormat(NumberType.Half)]
    public partial System.Numerics.Vector3? HalfVector { get; }

    [ChunkCase(4u)]
    [IntegerFormat(nameof(DynWidth))]
    public partial uint? DynWidthVal { get; }
  }

  [Test]
  public async Task TestChunkCaseFormattedPrimitivesAndKnownStructsRoundTrip() {
    var doc = new FormattedChunkCasesDoc { DynWidth = IntegerType.UInt16 };
    doc.AddChunk(1u, 1.5f);
    doc.AddChunk(2u, -2.5f);
    doc.AddChunk(3u, new System.Numerics.Vector3(1.5f, -2.0f, 3.25f));
    doc.AddChunk(4u, 0xBEEFu);

    await BinarySchemaAssert.WritesAndReadsIdentically(doc);

    using var bw = new SchemaBinaryWriter();
    doc.Write(bw);
    var raw = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(raw);
    var rt = br.ReadNew<FormattedChunkCasesDoc>();
    Assert.That(rt.HalfScalar, Is.EqualTo(1.5f));
    Assert.That(rt.FixedScalar, Is.EqualTo(-2.5f));
    Assert.That(rt.HalfVector, Is.EqualTo(new System.Numerics.Vector3(1.5f, -2.0f, 3.25f)));
    Assert.That(rt.DynWidthVal, Is.EqualTo(0xBEEFu));
  }
}

