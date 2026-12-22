using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.util.asserts;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;

namespace build;

internal partial class StructOfArraysBuildTests {
  public enum ShapeKind : byte {
    POINT = 1,
    BOX = 2,
  }

  public interface IShapePayload : IBinaryConvertible { }

  [BinarySchema]
  public sealed partial class PointPayload : IShapePayload {
    public short Radius { get; set; }
  }

  [BinarySchema]
  public sealed partial class BoxPayload : IShapePayload {
    public int Width { get; set; }
    public int Height { get; set; }
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  [AlignEnd(4)]
  public sealed partial class VertexClass : IBinaryConvertible {
    public ushort X { get; set; }

    [AlignStart(4)]
    public byte Flags { get; set; }

    [WHasValue(nameof(Extra))]
    [IntegerFormat(IntegerType.Byte)]
    public bool HasExtra { get; private set; }

    [RIf(nameof(HasExtra))]
    public uint? Extra { get; set; }
  }

  [BinarySchema]
  public partial struct VertexStruct : IBinaryConvertible {
    public ushort Id { get; set; }
    public byte Tag { get; set; }
  }

  [BinarySchema]
  [GenerateStructOfArrays]
  public partial struct ExportedPair<T> : IBinaryConvertible
      where T : IBinaryConvertible, new() {
    public byte Kind { get; set; }
    public T First { get; set; }
  }

  [BinarySchema]
  public sealed partial class ChildIndexedSoaItem
      : IBinaryConvertible, IChildOf<ParentChildSoaContainer>, IIndexed {
    [Ignore]
    public ParentChildSoaContainer Parent { get; set; } = null!;

    [Ignore]
    public int Index { get; set; }

    [WElementCountOf(nameof(Values))]
    public byte ValueCount { get; private set; }

    [RElementCount(nameof(ValueCount))]
    public ushort[] Values { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ParentChildSoaContainer : IBinaryConvertible {
    [WElementCountOf(nameof(Items))]
    public byte ItemCount { get; private set; }

    [StructOfArrays]
    [RElementCount(nameof(ItemCount))]
    public List<ChildIndexedSoaItem> Items { get; } = [];
  }

  [BinarySchema]
  public sealed partial class UnionSoaEntry : IBinaryConvertible {
    public ShapeKind Kind { get; set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(ShapeKind.POINT, typeof(PointPayload))]
    [SwitchCase(ShapeKind.BOX, typeof(BoxPayload))]
    public IShapePayload Payload { get; set; } = null!;
  }

  [BinarySchema]
  public sealed partial class AllSoaCollectionContainer : IBinaryConvertible {
    [WElementCountOf(nameof(ClassArray))]
    [WElementCountOf(nameof(ClassList))]
    [WElementCountOf(nameof(StructList))]
    [WElementCountOf(nameof(StructImmutable))]
    [WElementCountOf(nameof(StructMemory))]
    [WElementCountOf(nameof(StructReadOnlyMemory))]
    [WElementCountOf(nameof(GenericPairs))]
    public byte Count { get; private set; }

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public VertexClass[] ClassArray { get; set; } = [];

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public List<VertexClass> ClassList { get; } = [];

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public List<VertexStruct> StructList { get; } = [];

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public ImmutableArray<VertexStruct> StructImmutable { get; set; }

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public Memory<VertexStruct> StructMemory { get; set; }

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public ReadOnlyMemory<VertexStruct> StructReadOnlyMemory { get; set; }

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public ExportedPair<VertexStruct>[] GenericPairs { get; set; } = [];

    [StructOfArrays]
    [ElementCount(2)]
    public UnionSoaEntry[] Unions { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class KnownStructSoaContainer : IBinaryConvertible {
    public NumberType Format { get; set; }

    [StructOfArrays]
    [ElementCount(2)]
    public Vector3[] Positions { get; set; } = [];

    [StructOfArrays]
    [NumberFormat(NumberType.SNorm16)]
    [ElementCount(2)]
    public Vector2[] Normals { get; set; } = [];

    [StructOfArrays]
    [NumberFormat(nameof(Format))]
    [ElementCount(2)]
    public Vector2[] DynamicUvs { get; set; } = [];

    [StructOfArrays]
    [ColumnMajor]
    [ElementCount(2)]
    public Matrix3x2[] Matrices3x2 { get; set; } = [];

    [StructOfArrays]
    [ColumnMajor]
    [ElementCount(1)]
    public Matrix4x4[] Matrices4x4 { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class FixedStrideUntilEofSoa : IBinaryDeserializable {
    [StructOfArrays]
    [RUntilEof]
    public VertexStruct[] Items { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class KnownStructUntilEofSoa : IBinaryConvertible {
    [StructOfArrays]
    [RUntilEof]
    public Vector3[] Positions { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ByteLengthSoa : IBinaryConvertible {
    [WSequenceByteCountOf(nameof(Items))]
    public ushort ByteCount { get; private set; }

    [StructOfArrays]
    [RSequenceByteCount(nameof(ByteCount))]
    public VertexStruct[] Items { get; set; } = [];
  }

  [Test]
  public async Task TestSoaExactWireByteLayoutForMutableClassArray() {
    var container = new FixedClassHeaderContainer {
        Vertices = [
            new VertexClass { X = 0x1122, Flags = 0xA1, Extra = 0x12345678 },
            new VertexClass { X = 0x3344, Flags = 0xB2, Extra = null },
        ]
    };

    var bw = new SchemaBinaryWriter();
    container.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // VertexClass is BigEndian with [AlignEnd(4)] container tail:
    // Plane X (2 * 2B): 11 22 | 33 44 (offset 4, already 4-aligned for Flags)
    // Plane Flags (2 * 1B): A1 | B2 (offset 6)
    // Plane HasExtra (2 * 1B): 01 | 00 (offset 8)
    // Plane Extra (only element 0 because Extra=null on element 1): 12 34 56 78 (offset 12, aligned to 4)
    CollectionAssert.AreEqual(
        new byte[] {
            0x11, 0x22, 0x33, 0x44,
            0xA1, 0xB2,
            0x01, 0x00,
            0x12, 0x34, 0x56, 0x78,
        },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var roundTripped = br.ReadNew<FixedClassHeaderContainer>();
    Assert.AreEqual(0x1122, roundTripped.Vertices[0].X);
    Assert.AreEqual(0xA1, roundTripped.Vertices[0].Flags);
    Assert.IsTrue(roundTripped.Vertices[0].HasExtra);
    Assert.AreEqual(0x12345678u, roundTripped.Vertices[0].Extra);
    Assert.AreEqual(0x3344, roundTripped.Vertices[1].X);
    Assert.AreEqual(0xB2, roundTripped.Vertices[1].Flags);
    Assert.IsFalse(roundTripped.Vertices[1].HasExtra);
    Assert.IsNull(roundTripped.Vertices[1].Extra);
  }

  [BinarySchema]
  public sealed partial class FixedClassHeaderContainer : IBinaryConvertible {
    [StructOfArrays]
    [ElementCount(2)]
    public VertexClass[] Vertices { get; set; } = [];
  }

  [Test]
  public async Task TestAllSoaCollectionTypesRoundTrip() {
    var src = new AllSoaCollectionContainer {
        ClassArray = [
            new VertexClass { X = 10, Flags = 1, Extra = null },
            new VertexClass { X = 20, Flags = 2, Extra = 42 },
        ],
        ClassList = {
            new VertexClass { X = 30, Flags = 3, Extra = 7 },
            new VertexClass { X = 40, Flags = 4, Extra = null },
        },
        StructList = {
            new VertexStruct { Id = 100, Tag = 5 },
            new VertexStruct { Id = 200, Tag = 6 },
        },
        StructImmutable = [
            new VertexStruct { Id = 300, Tag = 7 },
            new VertexStruct { Id = 400, Tag = 8 },
        ],
        StructMemory = new[] {
            new VertexStruct { Id = 500, Tag = 9 },
            new VertexStruct { Id = 600, Tag = 10 },
        },
        StructReadOnlyMemory = new[] {
            new VertexStruct { Id = 700, Tag = 11 },
            new VertexStruct { Id = 800, Tag = 12 },
        },
        GenericPairs = [
            new ExportedPair<VertexStruct> {
                Kind = 1,
                First = new VertexStruct { Id = 901, Tag = 13 },
            },
            new ExportedPair<VertexStruct> {
                Kind = 2,
                First = new VertexStruct { Id = 902, Tag = 14 },
            },
        ],
        Unions = [
            new UnionSoaEntry { Payload = new BoxPayload { Width = 3, Height = 4 } },
            new UnionSoaEntry { Payload = new PointPayload { Radius = -5 } },
        ],
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<AllSoaCollectionContainer>();

    Assert.AreEqual(2, dst.Count);
    Assert.AreEqual(42u, dst.ClassArray[1].Extra);
    Assert.AreEqual(7u, dst.ClassList[0].Extra);
    Assert.AreEqual(new VertexStruct { Id = 200, Tag = 6 }, dst.StructList[1]);
    Assert.AreEqual(new VertexStruct { Id = 300, Tag = 7 }, dst.StructImmutable[0]);
    Assert.AreEqual(new VertexStruct { Id = 600, Tag = 10 }, dst.StructMemory.Span[1]);
    Assert.AreEqual(new VertexStruct { Id = 700, Tag = 11 }, dst.StructReadOnlyMemory.Span[0]);
    Assert.AreEqual(902, dst.GenericPairs[1].First.Id);
    Assert.AreEqual(ShapeKind.BOX, dst.Unions[0].Kind);
    Assert.AreEqual(4, ((BoxPayload) dst.Unions[0].Payload).Height);
    Assert.AreEqual(ShapeKind.POINT, dst.Unions[1].Kind);
    Assert.AreEqual(-5, ((PointPayload) dst.Unions[1].Payload).Radius);
  }

  [Test]
  public async Task TestKnownStructSoaExactWireOrderRoundTrip() {
    var src = new KnownStructSoaContainer {
        Format = NumberType.UNorm8,
        Positions = [new Vector3(1, 2, 3), new Vector3(4, 5, 6)],
        Normals = [new Vector2(0.5f, -0.5f), new Vector2(1.0f, 0.0f)],
        DynamicUvs = [new Vector2(0.0f, 1.0f), new Vector2(1.0f, 0.0f)],
        Matrices3x2 = [
            new Matrix3x2(1, 2, 3, 4, 5, 6),
            new Matrix3x2(7, 8, 9, 10, 11, 12),
        ],
        Matrices4x4 = [
            new Matrix4x4(
                1, 2, 3, 4,
                5, 6, 7, 8,
                9, 10, 11, 12,
                13, 14, 15, 16),
        ],
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<KnownStructSoaContainer>();

    CollectionAssert.AreEqual(src.Positions, dst.Positions);
    Assert.AreEqual(src.Normals[0].X, dst.Normals[0].X, 1e-4f);
    Assert.AreEqual(src.Normals[0].Y, dst.Normals[0].Y, 1e-4f);
    Assert.AreEqual(src.DynamicUvs[0].Y, dst.DynamicUvs[0].Y, 1e-3f);
    CollectionAssert.AreEqual(src.Matrices3x2, dst.Matrices3x2);
    CollectionAssert.AreEqual(src.Matrices4x4, dst.Matrices4x4);
  }

  [Test]
  public async Task TestChildIndexedNestedSequenceAndUntilEofRoundTrip() {
    var childSrc = new ParentChildSoaContainer {
        Items = {
            new ChildIndexedSoaItem { Values = [10, 20] },
            new ChildIndexedSoaItem { Values = [30, 40, 50] },
        },
    };

    var bw1 = new SchemaBinaryWriter();
    childSrc.Write(bw1);
    var bytes1 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw1);

    using var br1 = new SchemaBinaryReader(new MemoryStream(bytes1));
    var childDst = br1.ReadNew<ParentChildSoaContainer>();
    Assert.AreEqual(2, childDst.ItemCount);
    Assert.AreSame(childDst, childDst.Items[0].Parent);
    Assert.AreSame(childDst, childDst.Items[1].Parent);
    Assert.AreEqual(0, childDst.Items[0].Index);
    Assert.AreEqual(1, childDst.Items[1].Index);
    CollectionAssert.AreEqual(new ushort[] { 10, 20 }, childDst.Items[0].Values);
    CollectionAssert.AreEqual(new ushort[] { 30, 40, 50 }, childDst.Items[1].Values);

    // ByteLength & UntilEof fixed stride (VertexStruct = 3 bytes/elem: Id plane (2*2=4B) + Tag plane (2*1=2B))
    var byteLenSrc = new ByteLengthSoa {
        Items = [
            new VertexStruct { Id = 0x1234, Tag = 0xAA },
            new VertexStruct { Id = 0x5678, Tag = 0xBB },
        ],
    };
    var bw2 = new SchemaBinaryWriter();
    byteLenSrc.Write(bw2);
    var bytes2 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw2);
    CollectionAssert.AreEqual(
        new byte[] { 6, 0, 0x34, 0x12, 0x78, 0x56, 0xAA, 0xBB },
        bytes2);

    using var br2 = new SchemaBinaryReader(new MemoryStream(bytes2));
    var byteLenDst = br2.ReadNew<ByteLengthSoa>();
    CollectionAssert.AreEqual(byteLenSrc.Items, byteLenDst.Items);

    // Strip the 2-byte length header and test FixedStrideUntilEofSoa:
    var eofBytes = bytes2[2..];
    using var br3 = new SchemaBinaryReader(new MemoryStream(eofBytes));
    var eofDst = br3.ReadNew<FixedStrideUntilEofSoa>();
    CollectionAssert.AreEqual(byteLenSrc.Items, eofDst.Items);

    // Non-divisible trailing byte must fail divisibility check:
    using var brBad = new SchemaBinaryReader(new MemoryStream([.. eofBytes, 0xFF]));
    Assert.Catch(() => brBad.ReadNew<FixedStrideUntilEofSoa>());

    // KnownStruct UntilEof round-trip:
    var vecSrc = new KnownStructUntilEofSoa {
        Positions = [new Vector3(1, 2, 3), new Vector3(4, 5, 6)],
    };
    var bw4 = new SchemaBinaryWriter();
    vecSrc.Write(bw4);
    var bytes4 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw4);
    using var br4 = new SchemaBinaryReader(new MemoryStream(bytes4));
    var vecDst = br4.ReadNew<KnownStructUntilEofSoa>();
    CollectionAssert.AreEqual(vecSrc.Positions, vecDst.Positions);
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public sealed partial record ReadOnlyRecordEntry(
      ushort A,
      [property: IntegerFormat(IntegerType.Byte)] bool HasExtra,
      [property: RIf("HasExtra")] uint? Extra) : IBinaryConvertible;

  [BinarySchema]
  public readonly partial record struct ReadOnlyRecordStructEntry(ushort Id, byte Flags)
      : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class InitVertexEntry : IBinaryConvertible {
    [WElementCountOf(nameof(Values))]
    public byte ValueCount { get; init; }

    [RElementCount(nameof(ValueCount))]
    public ushort[] Values { get; init; } = [];

    [StringEncoding(TextEncoding.Ascii)]
    [NullTerminated]
    public string Label { get; init; } = "";
  }

  [BinarySchema]
  public sealed partial class MixedAoSAndSoaRecordContainer : IBinaryConvertible {
    [WElementCountOf(nameof(SoaRecords))]
    public byte RecordCount { get; init; }

    [StructOfArrays]
    [RElementCount(nameof(RecordCount))]
    public ReadOnlyRecordEntry[] SoaRecords { get; init; } = [];

    [ElementCount(1)]
    public ReadOnlyRecordEntry[] AosRecords { get; init; } = [];

    [StructOfArrays]
    [ElementCount(2)]
    public List<ReadOnlyRecordStructEntry> SoaStructList { get; init; } = [];

    [StructOfArrays]
    [ElementCount(2)]
    public ImmutableArray<ReadOnlyRecordStructEntry> SoaStructImmutable { get; init; }

    [StructOfArrays]
    [ElementCount(2)]
    public InitVertexEntry[] InitVertices { get; init; } = [];
  }

  [BinarySchema]
  public sealed partial class ReadNewUntilEofRecordContainer : IBinaryConvertible {
    [StructOfArrays]
    [RUntilEof]
    public ReadOnlyRecordStructEntry[] Entries { get; init; } = [];
  }

  [Test]
  public async Task TestReadNewRecordAndInitSoaRoundTripAndMixedReuse() {
    var src = new MixedAoSAndSoaRecordContainer {
        SoaRecords = [
            new ReadOnlyRecordEntry(0x1122, true, 0xAABBCCDD),
            new ReadOnlyRecordEntry(0x3344, false, null),
        ],
        AosRecords = [
            new ReadOnlyRecordEntry(0x5566, true, 0x12345678),
        ],
        SoaStructList = {
            new ReadOnlyRecordStructEntry(10, 1),
            new ReadOnlyRecordStructEntry(20, 2),
        },
        SoaStructImmutable = [
            new ReadOnlyRecordStructEntry(30, 3),
            new ReadOnlyRecordStructEntry(40, 4),
        ],
        InitVertices = [
            new InitVertexEntry { ValueCount = 2, Values = [100, 200], Label = "v0" },
            new InitVertexEntry { ValueCount = 1, Values = [300], Label = "v1" },
        ],
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = MixedAoSAndSoaRecordContainer.ReadNew(br);

    Assert.AreEqual(2, dst.RecordCount);
    CollectionAssert.AreEqual(src.SoaRecords, dst.SoaRecords);
    CollectionAssert.AreEqual(src.AosRecords, dst.AosRecords);
    CollectionAssert.AreEqual(src.SoaStructList, dst.SoaStructList);
    CollectionAssert.AreEqual(src.SoaStructImmutable, dst.SoaStructImmutable);
    CollectionAssert.AreEqual(new ushort[] { 100, 200 }, dst.InitVertices[0].Values);
    Assert.AreEqual("v0", dst.InitVertices[0].Label);
    CollectionAssert.AreEqual(new ushort[] { 300 }, dst.InitVertices[1].Values);
    Assert.AreEqual("v1", dst.InitVertices[1].Label);

    // Fixed-stride [RUntilEof] on ReadNew readonly record struct:
    var eofSrc = new ReadNewUntilEofRecordContainer {
        Entries = [
            new ReadOnlyRecordStructEntry(0x1020, 0xAA),
            new ReadOnlyRecordStructEntry(0x3040, 0xBB),
        ],
    };
    var bw2 = new SchemaBinaryWriter();
    eofSrc.Write(bw2);
    var bytes2 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw2);
    CollectionAssert.AreEqual(
        new byte[] { 0x20, 0x10, 0x40, 0x30, 0xAA, 0xBB },
        bytes2);
    using var br2 = new SchemaBinaryReader(new MemoryStream(bytes2));
    var eofDst = ReadNewUntilEofRecordContainer.ReadNew(br2);
    CollectionAssert.AreEqual(eofSrc.Entries, eofDst.Entries);
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public partial struct LargeBulkVertex : IBinaryConvertible {
    public float PositionX { get; set; }
    public ushort Index { get; set; }
    public byte Flags { get; set; }
  }

  [BinarySchema]
  public sealed partial record LargeBulkRecord(
      float X,
      uint Id,
      byte Flags,
      Vector2 Uv) : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class LargeBatchSoaContainer : IBinaryConvertible {
    [WElementCountOf(nameof(MutableVertices))]
    public int Count { get; private set; }

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public LargeBulkVertex[] MutableVertices { get; set; } = [];

    [StructOfArrays]
    [ElementCount(150)]
    public Vector3[] Positions { get; set; } = [];

    [StructOfArrays]
    [RUntilEof]
    public LargeBulkRecord[] Records { get; set; } = [];
  }

  [Test]
  public async Task TestLargeBatchAndBulkSpanPlaneRoundTrip() {
    const int n = 150;
    var mutable = new LargeBulkVertex[n];
    var records = new LargeBulkRecord[n];
    var positions = new Vector3[n];
    for (var i = 0; i < n; ++i) {
      mutable[i] = new LargeBulkVertex {
          PositionX = i * 1.25f,
          Index = (ushort) (i * 3 + 1),
          Flags = (byte) (i & 0xFF),
      };
      records[i] = new LargeBulkRecord(
          X: i * -0.5f,
          Id: (uint) (1000 + i),
          Flags: (byte) (255 - i),
          Uv: new Vector2(i / 150f, 1f - i / 150f));
      positions[i] = new Vector3(i, i * 2, i * 3);
    }

    var src = new LargeBatchSoaContainer {
        MutableVertices = mutable,
        Records = records,
        Positions = positions,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<LargeBatchSoaContainer>();

    Assert.AreEqual(n, dst.Count);
    CollectionAssert.AreEqual(src.MutableVertices, dst.MutableVertices);
    CollectionAssert.AreEqual(src.Records, dst.Records);
    CollectionAssert.AreEqual(src.Positions, dst.Positions);

    using var byteBr = new SchemaBinaryReader(bytes);
    var dstFromBytes = byteBr.ReadNew<LargeBatchSoaContainer>();
    Assert.AreEqual(n, dstFromBytes.Count);
    CollectionAssert.AreEqual(src.MutableVertices, dstFromBytes.MutableVertices);
    CollectionAssert.AreEqual(src.Records, dstFromBytes.Records);
    CollectionAssert.AreEqual(src.Positions, dstFromBytes.Positions);
  }

  [BinarySchema]
  public partial struct TexelBlock : IBinaryConvertible {
    public uint Pixels { get; set; }
    public ushort PaletteIndex { get; set; }
  }

  [BinarySchema]
  public sealed partial class ContiguousBytesSoaUntilEofContainer : IBinaryConvertible {
    [StructOfArrays]
    [RUntilEof]
    public TexelBlock[] Blocks { get; set; } = [];
  }

  [Test]
  public async Task TestContiguousByteArrayReaderDoesNotBypassSoaViaSpanFastPath() {
    const int n = 32;
    var blocks = new TexelBlock[n];
    var expectedPixels = new uint[n];
    var expectedPalettes = new ushort[n];
    for (var i = 0; i < n; ++i) {
      expectedPixels[i] = (uint) (0x10203000 + i);
      expectedPalettes[i] = (ushort) (100 + i);
      blocks[i] = new TexelBlock {
          Pixels = expectedPixels[i],
          PaletteIndex = expectedPalettes[i],
      };
    }

    var src = new ContiguousBytesSoaUntilEofContainer { Blocks = blocks };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Verify wire layout is actually SoA (all 32 Pixels first, then all 32 PaletteIndex).
    using var rawBr = new SchemaBinaryReader(bytes);
    var rawPixels = rawBr.ReadUInt32s(src.Blocks.Length);
    var rawPalettes = rawBr.ReadUInt16s(src.Blocks.Length);
    CollectionAssert.AreEqual(expectedPixels, rawPixels);
    CollectionAssert.AreEqual(expectedPalettes, rawPalettes);

    using var br = new SchemaBinaryReader(bytes);
    var dst = br.ReadNew<ContiguousBytesSoaUntilEofContainer>();
    CollectionAssert.AreEqual(src.Blocks, dst.Blocks);
  }

  [BinarySchema]
  public partial struct SoaTupleSubStruct : IBinaryConvertible {
    public ushort Code { get; set; }
    public byte Flags { get; set; }
  }

  [BinarySchema]
  public sealed partial record SoaTupleSubRecord(int Id, ushort Tag) : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class SoaTupleRoundTripContainer : IBinaryConvertible {
    [StructOfArrays]
    [ElementCount(25)]
    public (int Count, uint Offset)[] HeaderBlocks { get; set; } = [];

    [StructOfArrays]
    [ElementCount(20)]
    public (Vector3 Pos, SoaTupleSubStruct Sub, SoaTupleSubRecord Rec)[] ComplexTuples { get; set; } = [];

    [StructOfArrays]
    [RUntilEof]
    public (uint Pixels, ushort PaletteIndex)[] TailBlocks { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class SoaTupleVariantsContainer : IBinaryConvertible {
    [WElementCountOf(nameof(Items))]
    public ushort Count { get; private set; }

    [StructOfArrays]
    [RElementCount(nameof(Count))]
    public List<((byte A, byte B) Pair, int C)> Items { get; set; } = [];

    [StructOfArrays]
    [ElementCount(4)]
    public ImmutableArray<(int X, ushort Y)> ImmItems { get; set; } = ImmutableArray<(int, ushort)>.Empty;
  }

  [Test]
  public async Task TestStructOfArraysTuplesRoundTripAndWireOrder() {
    var headerBlocks = new (int Count, uint Offset)[25];
    for (var i = 0; i < headerBlocks.Length; ++i) {
      headerBlocks[i] = (i * 3 - 5, (uint) (0x1000 + i * 16));
    }

    var complex = new (Vector3 Pos, SoaTupleSubStruct Sub, SoaTupleSubRecord Rec)[20];
    for (var i = 0; i < complex.Length; ++i) {
      complex[i] = (
          new Vector3(i, i * 0.5f, -i),
          new SoaTupleSubStruct { Code = (ushort) (200 + i), Flags = (byte) (i & 0x7F) },
          new SoaTupleSubRecord(1000 + i, (ushort) (50 + i)));
    }

    var tailBlocks = new (uint Pixels, ushort PaletteIndex)[70];
    for (var i = 0; i < tailBlocks.Length; ++i) {
      tailBlocks[i] = ((uint) (0xA0B00000 + i), (ushort) (300 + i));
    }

    var src = new SoaTupleRoundTripContainer {
        HeaderBlocks = headerBlocks,
        ComplexTuples = complex,
        TailBlocks = tailBlocks,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Verify first plane on disk is all 25 Counts followed by all 25 Offsets (SoA!).
    using var rawBr = new SchemaBinaryReader(bytes);
    var rawCounts = rawBr.ReadInt32s(25);
    var rawOffsets = rawBr.ReadUInt32s(25);
    for (var i = 0; i < 25; ++i) {
      Assert.AreEqual(headerBlocks[i].Count, rawCounts[i]);
      Assert.AreEqual(headerBlocks[i].Offset, rawOffsets[i]);
    }

    using var streamBr = new SchemaBinaryReader(new MemoryStream(bytes));
    var dstStream = streamBr.ReadNew<SoaTupleRoundTripContainer>();
    CollectionAssert.AreEqual(src.HeaderBlocks, dstStream.HeaderBlocks);
    CollectionAssert.AreEqual(src.ComplexTuples, dstStream.ComplexTuples);
    CollectionAssert.AreEqual(src.TailBlocks, dstStream.TailBlocks);

    using var bytesBr = new SchemaBinaryReader(bytes);
    var dstBytes = bytesBr.ReadNew<SoaTupleRoundTripContainer>();
    CollectionAssert.AreEqual(src.HeaderBlocks, dstBytes.HeaderBlocks);
    CollectionAssert.AreEqual(src.ComplexTuples, dstBytes.ComplexTuples);
    CollectionAssert.AreEqual(src.TailBlocks, dstBytes.TailBlocks);
  }

  [Test]
  public async Task TestStructOfArraysNestedTupleListAndImmutableRoundTrip() {
    var src = new SoaTupleVariantsContainer {
        Items = [
            ((1, 2), 100),
            ((3, 4), 200),
            ((5, 6), 300),
        ],
        ImmItems = ImmutableArray.Create((10, (ushort) 1), (20, (ushort) 2), (30, (ushort) 3), (40, (ushort) 4)),
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(bytes);
    var dst = br.ReadNew<SoaTupleVariantsContainer>();
    Assert.AreEqual(3, dst.Count);
    CollectionAssert.AreEqual(src.Items, dst.Items);
    CollectionAssert.AreEqual(src.ImmItems, dst.ImmItems);
  }

  [BinarySchema]
  public partial struct MutablePointSoa : IBinaryConvertible {
    public int X { get; set; }
    public int Y { get; set; }
  }

  [BinarySchema]
  public partial class ReadOnlyStructSoaAssertHolder : IBinaryConvertible {
    [StructOfArrays]
    public ImmutableArray<MutablePointSoa> Points { get; } =
        ImmutableArray.Create(new MutablePointSoa { X = 1, Y = 2 }, new MutablePointSoa { X = 3, Y = 4 });
  }

  [Test]
  public async Task TestReadOnlyImmutableArrayMutableStructSoaRoundTrip() {
    var src = new ReadOnlyStructSoaAssertHolder();
    var rt = await BinarySchemaAssert.WritesAndReadsIdentically(src);
    Assert.AreEqual(2, rt.Points.Length);
    Assert.AreEqual(3, rt.Points[1].X);
    Assert.AreEqual(4, rt.Points[1].Y);
  }
}
