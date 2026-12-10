using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class PointersToElementsBuildTests {
  [BinarySchema]
  public sealed partial class ChunkElement
      : IBinaryConvertible, IChildOf<InlinePointerChunk>, IIndexed {
    [Skip] public InlinePointerChunk Parent { get; set; } = null!;
    [Skip] public int Index { get; set; }

    [NullTerminatedString]
    public string Label { get; set; } = "";
  }

  [BinarySchema]
  public sealed partial class InlinePointerChunk : IBinaryConvertible {
    [SequenceLengthSource(SchemaIntegerType.UINT32)]
    [PointersToElements(SchemaIntegerType.UINT32)]
    public ChunkElement[] Items { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class SlotEntry : IBinaryConvertible {
    public ushort Value { get; set; }
  }

  [BinarySchema]
  [LocalPositions]
  [WEmitSectionAtEnd("Entries", 8)]
  [WEmitSectionAtEnd("Names", 4)]
  public sealed partial class OutOfLinePointerContainer : IBinaryConvertible {
    public ushort Magic { get; set; }

    [SequenceLengthSource(SchemaIntegerType.UINT16)]
    [PointersToElements(SchemaIntegerType.UINT32, 0)]
    [WAddToSection("Entries")]
    public List<SlotEntry?> Entries { get; } = [];

    [PointersToElements(SchemaIntegerType.UINT32, 0)]
    [NullTerminatedString]
    [WAddToSection("Names")]
    public string?[] Names { get; } = new string?[3];

    public byte HeaderEnd { get; set; }
  }

  [BinarySchema]
  public sealed partial class NullableIntPointerTable : IBinaryConvertible {
    [SequenceLengthSource(SchemaIntegerType.BYTE)]
    [PointersToElements(SchemaIntegerType.UINT32, -1)]
    public int?[] Numbers { get; set; } = [];
  }

  [Test]
  public async Task TestInlinePointerTableWithChildAndIndexedRoundTrips() {
    var src = new InlinePointerChunk {
        Items = [
            new ChunkElement { Label = "Alpha" },
            new ChunkElement { Label = "Beta" },
        ],
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 4 (count=2) + 8 (2 uint ptrs: 12, 18) + 6 ("Alpha\0") + 5 ("Beta\0") = 23
    Assert.AreEqual(23, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<InlinePointerChunk>();

    Assert.AreEqual(2, dst.Items.Length);
    Assert.AreSame(dst, dst.Items[0].Parent);
    Assert.AreSame(dst, dst.Items[1].Parent);
    Assert.AreEqual(0, dst.Items[0].Index);
    Assert.AreEqual(1, dst.Items[1].Index);
    Assert.AreEqual("Alpha", dst.Items[0].Label);
    Assert.AreEqual("Beta", dst.Items[1].Label);
  }

  [Test]
  public async Task TestOutOfLineSectionPointerTablesWithLocalPositionsAndNullsRoundTrip() {
    var src = new OutOfLinePointerContainer {
        Magic = 0x4242,
        Entries = {
            new SlotEntry { Value = 111 },
            null,
            new SlotEntry { Value = 333 },
        },
        HeaderEnd = 0xAA,
    };
    src.Names[0] = "Zero";
    src.Names[1] = null;
    src.Names[2] = "Two";

    var bw = new SchemaBinaryWriter();
    bw.WriteUInt32(0x11223344); // outer offset 4 to test [LocalPositions]
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Inside local space:
    // Header: Magic(2) + Count(2) + Entries ptrs(12) + Names ptrs(12) + HeaderEnd(1) = 29 bytes
    // Wait: bw absolute position = 4 + 29 = 33 -> Entries Align(8) -> 40 (local 36): 2*2=4 bytes -> 44
    // Names Align(4) -> stays 44 (local 40): "Zero\0"(5) + "Two\0"(4) = 9 bytes -> 53 total!
    Assert.AreEqual(53, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(0x11223344u, br.ReadUInt32());
    var dst = br.ReadNew<OutOfLinePointerContainer>();

    Assert.AreEqual(0x4242, dst.Magic);
    Assert.AreEqual(0xAA, dst.HeaderEnd);
    Assert.AreEqual(3, dst.Entries.Count);
    Assert.AreEqual(111, dst.Entries[0]!.Value);
    Assert.IsNull(dst.Entries[1]);
    Assert.AreEqual(333, dst.Entries[2]!.Value);
    CollectionAssert.AreEqual(new[] { "Zero", null, "Two" }, dst.Names);
  }

  [Test]
  public async Task TestNullableValueTypeElementsWithNegativeNullPointerSentinelRoundTrips() {
    var src = new NullableIntPointerTable {
        Numbers = [10, null, -99],
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 1 (count=3) + 12 (3 uint ptrs) + 8 (2 int32 values) = 21 bytes
    Assert.AreEqual(21, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<NullableIntPointerTable>();

    Assert.AreEqual(3, dst.Numbers.Length);
    Assert.AreEqual(10, dst.Numbers[0]);
    Assert.IsNull(dst.Numbers[1]);
    Assert.AreEqual(-99, dst.Numbers[2]);
  }
}

