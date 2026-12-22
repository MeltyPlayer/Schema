using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.util.asserts;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;

namespace build;

internal partial class UntilAndTerminatedByBuildTests {
  public enum PacketTag : ushort {
    DATA = 1,
    EOF = 0xFFFF,
  }

  [BinarySchema]
  public partial class QuotedRecord : IBinaryConvertible {
    [TerminatedBy('"')]
    public readonly string OpenQuote = "";

    [TerminatedBy('"')]
    public string Value { get; set; }

    [TerminatedBy(';')]
    [StringEncoding(TextEncoding.Utf8)]
    public string Utf8Tail { get; set; }
  }

  [BinarySchema]
  public partial class SentinelSequences : IBinaryConvertible {
    [WSizeOfMember(nameof(Tags))]
    public uint TagsByteCount { get; private set; }

    [UntilSentinel(PacketTag.EOF)]
    public PacketTag[] Tags { get; set; }

    [UntilSentinel((byte)0xFF, IncludeTerminator = true)]
    public List<byte> Bytes { get; } = new();
  }

  [BinarySchema]
  public partial class ChildEntry : IBinaryConvertible, IChildOf<PredicateParent>, IIndexed {
    public PredicateParent Parent { get; set; }
    public int Index { get; set; }
    public byte Tag { get; set; }
    public ushort Value { get; set; }

    [Ignore]
    public bool IsEndTag => this.Tag == 0xFF;
  }

  [BinarySchema]
  public partial class SimpleEntry : IBinaryConvertible {
    public byte Tag { get; set; }
    public ushort Value { get; set; }
  }

  [BinarySchema]
  public partial class PredicateParent : IBinaryConvertible {
    private static bool IsChildEnd_(ChildEntry entry) => entry.IsEndTag;
    private ChildEntry CreateEnd_() => new() { Tag = 0xFF, Value = 0 };

    [UntilPredicate(nameof(IsChildEnd_), Terminator = nameof(CreateEnd_))]
    public List<ChildEntry> Entries { get; } = new();
  }

  [BinarySchema]
  public partial class InclusiveContainer : IBinaryConvertible {
    private bool IsEnd_(SimpleEntry entry) => entry.Tag == 0;

    [UntilPredicate(nameof(IsEnd_), IncludeTerminator = true)]
    public SimpleEntry[] Entries { get; set; }
  }

  [Test]
  public async Task TestTerminatedByRoundTrip() {
    var src = new QuotedRecord {
        Value = "hello world",
        Utf8Tail = "alpha",
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        System.Text.Encoding.ASCII.GetBytes("\"hello world\"")
              .Concat(System.Text.Encoding.UTF8.GetBytes("alpha;"))
              .ToArray(),
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<QuotedRecord>();
    Assert.AreEqual("hello world", dst.Value);
    Assert.AreEqual("alpha", dst.Utf8Tail);
  }

  [Test]
  public async Task TestConstAndEnumSentinelRoundTrip() {
    var src = new SentinelSequences {
        Tags = [PacketTag.DATA, PacketTag.DATA],
        Bytes = { 10, 20, 0xFF },
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SentinelSequences>();
    Assert.AreEqual(6u, dst.TagsByteCount);
    CollectionAssert.AreEqual(new[] { PacketTag.DATA, PacketTag.DATA }, dst.Tags);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 0xFF }, dst.Bytes);
  }

  [Test]
  public async Task TestEmptySentinelSequenceRoundTrip() {
    var src = new SentinelSequences {
        Tags = [],
        Bytes = { 0xFF },
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SentinelSequences>();
    Assert.AreEqual(2u, dst.TagsByteCount);
    CollectionAssert.IsEmpty(dst.Tags);
    CollectionAssert.AreEqual(new byte[] { 0xFF }, dst.Bytes);
  }

  [Test]
  public async Task TestPredicateTerminatorMethodWithChildAndIndexRoundTrip() {
    var src = new PredicateParent {
        Entries = {
            new ChildEntry { Tag = 1, Value = 100 },
            new ChildEntry { Tag = 2, Value = 200 },
        },
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<PredicateParent>();
    Assert.AreEqual(2, dst.Entries.Count);
    Assert.AreSame(dst, dst.Entries[0].Parent);
    Assert.AreEqual(0, dst.Entries[0].Index);
    Assert.AreEqual(100, dst.Entries[0].Value);
    Assert.AreSame(dst, dst.Entries[1].Parent);
    Assert.AreEqual(1, dst.Entries[1].Index);
    Assert.AreEqual(200, dst.Entries[1].Value);
  }

  [Test]
  public void TestInclusiveUntilWriteAssertsTerminatorPresent() {
    var missingEnd = new InclusiveContainer {
        Entries = [new SimpleEntry { Tag = 1, Value = 5 }],
    };

    var bw = new SchemaBinaryWriter();
    Assert.Throws<Asserts.AssertionException>(() => missingEnd.Write(bw));

    var empty = new InclusiveContainer {
        Entries = [],
    };
    Assert.Throws<Asserts.AssertionException>(() => empty.Write(bw));
  }

  [BinarySchema]
  public partial struct StructEntry : IBinaryConvertible {
    public byte Kind { get; set; }
    public ushort Value { get; set; }
  }

  [BinarySchema]
  public partial class StructPredicateContainer : IBinaryConvertible {
    private static bool IsEnd_(in StructEntry entry) => entry.Kind == 0xFF;
    private static StructEntry EndEntry_ => new() { Kind = 0xFF, Value = 0 };

    [UntilPredicate(nameof(IsEnd_), Terminator = nameof(EndEntry_))]
    public StructEntry[] Items { get; set; }
  }

  [Test]
  public async Task TestStructPredicateWithInParamAndPropertyTerminator() {
    var src = new StructPredicateContainer {
        Items = [
            new StructEntry { Kind = 1, Value = 42 },
            new StructEntry { Kind = 2, Value = 84 },
        ],
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<StructPredicateContainer>();
    Assert.AreEqual(2, dst.Items.Length);
    Assert.AreEqual(1, dst.Items[0].Kind);
    Assert.AreEqual(42, dst.Items[0].Value);
    Assert.AreEqual(2, dst.Items[1].Kind);
    Assert.AreEqual(84, dst.Items[1].Value);
  }

  [BinarySchema]
  public partial class BraceLiteralSchema : IBinaryConvertible {
    [TerminatedBy('}')]
    public string Body { get; set; } = "";
  }

  [Test]
  public async Task TestTerminatedByRightBraceRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new BraceLiteralSchema { Body = "hello" });
  }

  [BinarySchema]
  public partial class VarintAndFixedPointUntilSchema : IBinaryConvertible {
    [WSequenceByteCountOf(nameof(FixedNames))]
    public byte NamesByteLen { get; private set; }

    [RSequenceByteCount(nameof(NamesByteLen))]
    [CharCount(4)]
    public string[] FixedNames { get; set; } = ["abcd", "efgh"];

    [NumberFormat(NumberType.ULeb128)]
    [UntilSentinel(0UL)]
    public ulong[] VarintCounts { get; set; } = [10UL, 300UL];

    [FixedPoint(1, 7, 8)]
    [UntilSentinel(-0.5f)]
    public float[] FixedFloats { get; set; } = [1.5f, 2.25f];
  }

  [Test]
  public async Task TestVarintAndFixedPointSentinelsRoundTrip() {
    var src = new VarintAndFixedPointUntilSchema();
    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<VarintAndFixedPointUntilSchema>();
    Assert.AreEqual(8, dst.NamesByteLen);
    CollectionAssert.AreEqual(src.FixedNames, dst.FixedNames);
    CollectionAssert.AreEqual(src.VarintCounts, dst.VarintCounts);
    CollectionAssert.AreEqual(src.FixedFloats, dst.FixedFloats);
  }

  [BinarySchema]
  public sealed partial class FirstMemberWeightEntry : IBinaryConvertible {
    public uint JObjOffset { get; set; }
    public float Weight { get; set; }
  }

  [BinarySchema]
  public sealed partial record FirstMemberStringEntry(
      [property: NullTerminated] string Name,
      ushort Value) : IBinaryConvertible<FirstMemberStringEntry>;

  [BinarySchema]
  public sealed partial class FirstMemberSentinelHost : IBinaryConvertible {
    [UntilSentinel(0u, FirstMemberOnly = true)]
    public List<FirstMemberWeightEntry> Weights { get; } = [];

    [UntilSentinel("END", FirstMemberOnly = true)]
    public List<FirstMemberStringEntry> Named { get; } = [];

    public uint TrailingCheck { get; set; }
  }

  [Test]
  public async Task TestFirstMemberOnlySentinelRoundTripAndWireSize() {
    var src = new FirstMemberSentinelHost {
        TrailingCheck = 0xCAFEBABEu,
    };
    src.Weights.Add(new FirstMemberWeightEntry { JObjOffset = 0x10, Weight = 0.25f });
    src.Weights.Add(new FirstMemberWeightEntry { JObjOffset = 0x20, Weight = 0.75f });
    src.Named.Add(new FirstMemberStringEntry("AB", 123));

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 2*(4+4) + 4(sentinel uint 0) + (3+2) + 4("END\0") + 4(TrailingCheck) = 33 bytes
    Assert.AreEqual(33, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<FirstMemberSentinelHost>();
    Assert.AreEqual(2, dst.Weights.Count);
    Assert.AreEqual(0x10u, dst.Weights[0].JObjOffset);
    Assert.AreEqual(0.25f, dst.Weights[0].Weight);
    Assert.AreEqual(0x20u, dst.Weights[1].JObjOffset);
    Assert.AreEqual(0.75f, dst.Weights[1].Weight);
    Assert.AreEqual(1, dst.Named.Count);
    Assert.AreEqual("AB", dst.Named[0].Name);
    Assert.AreEqual(123, dst.Named[0].Value);
    Assert.AreEqual(0xCAFEBABEu, dst.TrailingCheck);
    Assert.AreEqual(bytes.Length, br.Position);
  }

  [BinarySchema]
  public sealed partial class FirstMemberFixedPointEntry : IBinaryConvertible {
    [FixedPoint(1, 7, 8)]
    public float Marker { get; set; }
    public byte Data { get; set; }
  }

  [BinarySchema]
  [Endianness(Endianness.LittleEndian)]
  public sealed partial class FirstMemberEndianStringEntry : IBinaryConvertible {
    [BigEndian]
    [TerminatedBy('\n')]
    [StringEncoding(TextEncoding.Utf8)]
    public string Header { get; set; } = "";

    public ushort Payload { get; set; }
  }

  [BinarySchema]
  public sealed partial class ExtendedFirstMemberHost : IBinaryConvertible {
    [UntilSentinel(0f, FirstMemberOnly = true)]
    public List<FirstMemberFixedPointEntry> FixedEntries { get; } = [];

    [UntilSentinel("QUIT", FirstMemberOnly = true)]
    public List<FirstMemberEndianStringEntry> Lines { get; } = [];
  }

  [Test]
  public async Task TestFirstMemberOnlyEmptyFixedPointAndEncodedStringsRoundTrip() {
    // Empty FixedEntries + 1 encoded line
    var emptyFirst = new ExtendedFirstMemberHost();
    emptyFirst.Lines.Add(new FirstMemberEndianStringEntry { Header = "café", Payload = 0x1234 });
    var dstEmpty = await BinarySchemaAssert.WritesAndReadsIdentically(emptyFirst);
    Assert.IsEmpty(dstEmpty.FixedEntries);
    Assert.AreEqual(1, dstEmpty.Lines.Count);
    Assert.AreEqual("café", dstEmpty.Lines[0].Header);
    Assert.AreEqual(0x1234, dstEmpty.Lines[0].Payload);

    // Non-empty FixedPoint first member
    var fpSrc = new ExtendedFirstMemberHost();
    fpSrc.FixedEntries.Add(new FirstMemberFixedPointEntry { Marker = 1.5f, Data = 0x55 });
    var dstFp = await BinarySchemaAssert.WritesAndReadsIdentically(fpSrc);
    Assert.AreEqual(1, dstFp.FixedEntries.Count);
    Assert.AreEqual(1.5f, dstFp.FixedEntries[0].Marker);
    Assert.AreEqual(0x55, dstFp.FixedEntries[0].Data);
  }
}
