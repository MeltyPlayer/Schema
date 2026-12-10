using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class SectionBuildTests {
  [BinarySchema]
  [LocalPositions]
  [WEmitSectionAtEnd("Data")]
  [WEmitSectionAtEnd("Strings")]
  [AlignEnd(16)]
  public sealed partial class OutOfLineHeaderContainer : IBinaryConvertible {
    [WPointerTo(nameof(Title))]
    public uint TitleOffset { get; private set; }

    [WPointerTo(nameof(Values))]
    public uint ValuesOffset { get; private set; }

    [WLengthOfSequence(nameof(Values))]
    public uint InlineCount { get; private set; }

    [RAtPosition(nameof(TitleOffset))]
    [NullTerminatedString]
    [WAddToSection("Strings")]
    public string Title { get; set; } = "";

    [RAtPosition(nameof(ValuesOffset))]
    [RSequenceLengthSource(nameof(InlineCount))]
    [WAddToSection("Data")]
    public ushort[] Values { get; set; } = [];
  }

  [BinarySchema]
  [WEmitSectionAtEnd("Strings")]
  public sealed partial class NullableSectionPacket : IBinaryConvertible {
    public ushort HeaderId { get; set; }

    [WPointerToOrNull(nameof(OptionalLabel), 0)]
    public uint LabelPtr { get; private set; }

    [RAtPositionOrNull(nameof(LabelPtr), 0)]
    [NullTerminatedString]
    [WAddToSection("Strings")]
    public string? OptionalLabel { get; set; }
  }

  public interface ISectionUnionPayload : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class TextPayload : ISectionUnionPayload {
    [NullTerminatedString]
    public string Text { get; set; } = "";
  }

  [BinarySchema]
  [WEmitSectionAtEnd("Payloads")]
  public sealed partial class SectionedUnionEnvelope : IBinaryConvertible {
    public byte Kind { get; private set; }

    [WSizeOfMember(nameof(Payload))]
    public uint PayloadSize { get; private set; }

    [WPointerTo(nameof(Payload))]
    public uint PayloadOffset { get; private set; }

    [RAtPosition(nameof(PayloadOffset))]
    [RSubreadSizeSource(nameof(PayloadSize))]
    [WAddToSection("Payloads")]
    [SwitchOn(nameof(Kind))]
    [UnionCase(3, typeof(TextPayload))]
    public ISectionUnionPayload Payload { get; set; } = new TextPayload();
  }

  [Test]
  public async Task TestOutOfLineSectionsFlushInDeclaredOrderWithLocalPositionsAndAlign() {
    var src = new OutOfLineHeaderContainer {
        Title = "Hi",
        Values = [0x1111, 0x2222, 0x3333],
    };

    var bw = new SchemaBinaryWriter();
    // Write 4 leading bytes before container to verify [LocalPositions] works across sections.
    bw.WriteUInt32(0xDEADBEEF);
    bw.PushLocalSpace();
    src.Write(bw);
    bw.PopLocalSpace();
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Header inside local space is 12 bytes: TitleOffset(4) + ValuesOffset(4) + InlineCount(4) = 12 (local).
    // Note bw total stream position before "Data" align(8): 4 + 12 = 16 -> Align(8) stays at local 12 (stream 16).
    // "Data" writes 3 ushorts = 6 bytes -> local 18 (stream 22).
    // "Strings" Align(4) -> stream 24 (local 20), writes "Hi\0" (3 bytes) -> local 23 (stream 27).
    // AlignEnd(16) -> stream 32 (total bytes = 32).
    Assert.AreEqual(32, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(0xDEADBEEFu, br.ReadUInt32());
    br.PushLocalSpace();
    var dst = br.ReadNew<OutOfLineHeaderContainer>();
    br.PopLocalSpace();

    Assert.AreEqual("Hi", dst.Title);
    CollectionAssert.AreEqual(new ushort[] { 0x1111, 0x2222, 0x3333 }, dst.Values);
    Assert.IsTrue(dst.ValuesOffset < dst.TitleOffset);
  }

  [Test]
  public async Task TestNullableSectionSkipsSectionEmitWhenNull() {
    var nullSrc = new NullableSectionPacket {
        HeaderId = 55,
        OptionalLabel = null,
    };

    var bwNull = new SchemaBinaryWriter();
    nullSrc.Write(bwNull);
    var nullBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwNull);
    // 2 (HeaderId) + 4 (LabelPtr = 0), no alignment bytes added in empty section!
    Assert.AreEqual(6, nullBytes.Length);

    using (var brNull = new SchemaBinaryReader(new MemoryStream(nullBytes))) {
      var dstNull = brNull.ReadNew<NullableSectionPacket>();
      Assert.AreEqual(55, dstNull.HeaderId);
      Assert.AreEqual(0u, dstNull.LabelPtr);
      Assert.IsNull(dstNull.OptionalLabel);
    }

    var nonNullSrc = new NullableSectionPacket {
        HeaderId = 77,
        OptionalLabel = "ok",
    };

    var bwNonNull = new SchemaBinaryWriter();
    nonNullSrc.Write(bwNonNull);
    var nonNullBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwNonNull);
    // 6 header bytes -> "ok\0" = 9 bytes
    Assert.AreEqual(9, nonNullBytes.Length);

    using (var brNonNull = new SchemaBinaryReader(new MemoryStream(nonNullBytes))) {
      var dstNonNull = brNonNull.ReadNew<NullableSectionPacket>();
      Assert.AreEqual(77, dstNonNull.HeaderId);
      Assert.AreEqual(6u, dstNonNull.LabelPtr);
      Assert.AreEqual("ok", dstNonNull.OptionalLabel);
    }
  }

  [Test]
  public async Task TestSectionComposesWithSwitchOnAndSubreadSizeSource() {
    var src = new SectionedUnionEnvelope {
        Payload = new TextPayload { Text = "abc" },
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Header: Kind(1) + PayloadSize(4) + PayloadOffset(4) = 9
    // "Payloads" writes "abc\0" (4 bytes) at offset 9 -> total 13 bytes
    Assert.AreEqual(13, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SectionedUnionEnvelope>();

    Assert.AreEqual(3, dst.Kind);
    Assert.AreEqual(4u, dst.PayloadSize);
    Assert.AreEqual(9u, dst.PayloadOffset);
    Assert.IsInstanceOf<TextPayload>(dst.Payload);
    Assert.AreEqual("abc", ((TextPayload) dst.Payload).Text);
  }

  [BinarySchema]
  public sealed partial class EntryWithSectionedName : IBinaryConvertible {
    [WPointerTo(nameof(Name))]
    public uint NameOffset { get; private set; }

    public byte Tag { get; set; }

    [RAtPosition(nameof(NameOffset))]
    [NullTerminatedString]
    [WAddToSection("Strings")]
    public string Name { get; set; } = "";
  }

  [BinarySchema]
  [LocalPositions]
  [WEmitSectionAtEnd("Strings")]
  public sealed partial class PooledStringEntriesContainer : IBinaryConvertible {
    public ushort Header { get; set; }

    [SequenceLengthSource(SchemaIntegerType.BYTE)]
    public EntryWithSectionedName[] Entries { get; set; } = [];
  }

  [Test]
  public async Task TestSequenceOfChildContainersFeedsParentSectionWithoutKeyCollision() {
    var src = new PooledStringEntriesContainer {
        Header = 0x1234,
        Entries = [
            new EntryWithSectionedName { Tag = 10, Name = "First" },
            new EntryWithSectionedName { Tag = 20, Name = "Second" },
        ],
    };

    var bw = new SchemaBinaryWriter();
    bw.WriteUInt32(0xCAFEBABE); // outer offset 4 to test [LocalPositions]
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Local space starts at 4:
    // Header(2) + Count(1) + Entry0(ptr 4 + tag 1) + Entry1(ptr 4 + tag 1) = 13 local bytes
    // Strings at end: "First\0"(6) at local 13, "Second\0"(7) at local 19 -> total 4 + 13 + 13 = 30
    Assert.AreEqual(30, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(0xCAFEBABEu, br.ReadUInt32());
    var dst = br.ReadNew<PooledStringEntriesContainer>();

    Assert.AreEqual(0x1234, dst.Header);
    Assert.AreEqual(2, dst.Entries.Length);
    Assert.AreEqual(10, dst.Entries[0].Tag);
    Assert.AreEqual("First", dst.Entries[0].Name);
    Assert.AreEqual(13u, dst.Entries[0].NameOffset);
    Assert.AreEqual(20, dst.Entries[1].Tag);
    Assert.AreEqual("Second", dst.Entries[1].Name);
    Assert.AreEqual(19u, dst.Entries[1].NameOffset);
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public sealed partial class BigEndianGrandChild : IBinaryConvertible {
    [WPointerTo(nameof(Data))]
    public uint DataOffset { get; private set; }

    [RAtPosition(nameof(DataOffset))]
    [WAddToSection("Data")]
    public ushort Data { get; set; }
  }

  [BinarySchema]
  [WEmitSectionAtEnd("Payloads")]
  [WEmitSectionAtEnd("Data")]
  [WEmitSectionAtEnd("Strings")]
  public sealed partial class MultiLevelEndianArchive : IBinaryConvertible {
    public byte Kind { get; set; }

    [SubreadSizeSource(SchemaIntegerType.UINT32)]
    public EntryWithSectionedName Middle { get; set; } = new();

    [WAddToSection("Payloads")]
    public BigEndianGrandChild Inner { get; set; } = new();
  }

  [Test]
  public async Task TestGrandchildSectionPreservesContainerEndiannessAndExcludesSubreadSize() {
    var src = new MultiLevelEndianArchive {
        Kind = 7,
        Middle = new EntryWithSectionedName { Tag = 99, Name = "Mid" },
        Inner = new BigEndianGrandChild { Data = 0x1122 },
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 1 (Kind) + 4 (Subwrite size of Middle inline = 5) + 5 (Middle: ptr 4 + tag 1)
    // + Payloads (Inner: 4 BE offset) + Data (2 BE: 0x11, 0x22) + Strings ("Mid\0" = 4)
    // = 1 + 4 + 5 + 4 + 2 + 4 = 20 bytes
    Assert.AreEqual(20, bytes.Length);
    // Middle's SubreadSize stored at bytes[1..5] should be 5 (excludes deferred "Mid\0")
    Assert.AreEqual(5u, System.BitConverter.ToUInt32(bytes, 1));
    // Data written BE: 0x11, 0x22 at offsets 14..16
    Assert.AreEqual(0x11, bytes[14]);
    Assert.AreEqual(0x22, bytes[15]);
  }

  [Test]
  public void TestRuntimeUnemittedSectionInsideManualLocalSpaceThrowsInCompleteAndCopyTo() {
    var standalone = new EntryWithSectionedName { Tag = 1, Name = "Orphan" };
    var bw = new SchemaBinaryWriter();
    bw.PushSectionScope("Strings");
    bw.PushLocalSpace();
    standalone.Write(bw);
    bw.PopLocalSpace();
    bw.PopAndEmitSectionScope("Strings");

    using var ms = new System.IO.MemoryStream();
    var ex = Assert.Throws<System.InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("Strings", ex!.Message);
  }
}

