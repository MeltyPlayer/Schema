using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;


namespace build;

internal partial class PointersToElementsBuildTests {
  [BinarySchema]
  public sealed partial class ChunkElement
      : IBinaryConvertible, IChildOf<InlinePointerChunk>, IIndexed {
    [Ignore] public InlinePointerChunk Parent { get; set; } = null!;
    [Ignore] public int Index { get; set; }

    [NullTerminated]
    public string Label { get; set; } = "";
  }

  [BinarySchema]
  public sealed partial class InlinePointerChunk : IBinaryConvertible {
    [SequenceLength(SchemaIntegerType.UInt32)]
    [PointersToElements(SchemaIntegerType.UInt32)]
    public ChunkElement[] Items { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class SlotEntry : IBinaryConvertible {
    public ushort Value { get; set; }
  }

  [BinarySchema]
  [PositionScope]
  [WEmitQueueAtEnd("Entries")]
  [WEmitQueueAtEnd("Names")]
  public sealed partial class OutOfLinePointerContainer : IBinaryConvertible {
    public ushort Magic { get; set; }

    [SequenceLength(SchemaIntegerType.UInt16)]
    [PointersToElementsOrNull(SchemaIntegerType.UInt32)]
    [WDeferToQueue("Entries")]
    public List<SlotEntry?> Entries { get; } = [];

    [PointersToElementsOrNull(SchemaIntegerType.UInt32)]
    [NullTerminated]
    [WDeferToQueue("Names")]
    public string?[] Names { get; } = new string?[3];

    public byte HeaderEnd { get; set; }
  }

  [BinarySchema]
  public sealed partial class NullableIntPointerTable : IBinaryConvertible {
    [SequenceLength(SchemaIntegerType.Byte)]
    [PointersToElementsOrNull(SchemaIntegerType.UInt32, -1)]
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
  public async Task TestOutOfLineSectionPointerTablesWithPositionScopeAndNullsRoundTrip() {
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
    bw.WriteUInt32(0x11223344); // outer offset 4 to test [PositionScope]
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Inside local space:
    // Header: Magic(2) + Count(2) + Entries ptrs(12) + Names ptrs(12) + HeaderEnd(1) = 29 bytes
    // Entries: 2*2 = 4 bytes -> Names: "Zero\0"(5) + "Two\0"(4) = 9 bytes
    // Total with 4-byte prefix = 4 + 29 + 4 + 9 = 46!
    Assert.AreEqual(46, bytes.Length);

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

  [BinarySchema]
  [WEmitQueueAtEnd("strings")]
  public partial class StringTable : IBinaryConvertible {
    [WLengthOfSequence(nameof(Values))]
    private uint count_;

    [RSequenceLength(nameof(count_))]
    [PointersToElements(SchemaIntegerType.UInt32)]
    [WDeferToQueue("strings")]
    [NullTerminated]
    public string[] Values { get; set; } = [];

    [WLengthOfSequence(nameof(ListValues))]
    private uint listCount_;

    [RSequenceLength(nameof(listCount_))]
    [PointersToElements(SchemaIntegerType.UInt32)]
    [WDeferToQueue("strings")]
    [NullTerminated]
    public List<string> ListValues { get; set; } = [];
  }

  [Test]
  public void TestPointersToStringSequencesRoundTrip() {
    var value = new StringTable {
        Values = ["alpha", "beta", "gamma"],
        ListValues = ["one", "two"],
    };
    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter();
    value.Write(bw);
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;

    var br = new SchemaBinaryReader(ms);
    var parsed = br.ReadNew<StringTable>();
    Assert.That(parsed.Values, Is.EqualTo(value.Values));
    Assert.That(parsed.ListValues, Is.EqualTo(value.ListValues));
  }
}

