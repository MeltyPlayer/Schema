using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class SectionBuildTests {
  [BinarySchema]
  [BasePositionScope]
  [WEmitDeferredAtEnd("Data")]
  [WEmitDeferredAtEnd("Strings")]
  [AlignEnd(16)]
  public sealed partial class OutOfLineHeaderContainer : IBinaryConvertible {
    [WPointerTo(nameof(Title))]
    public uint TitleOffset { get; private set; }

    [WPointerTo(nameof(Values))]
    public uint ValuesOffset { get; private set; }

    [WElementCountOf(nameof(Values))]
    public uint InlineCount { get; private set; }

    [RAtPointer(nameof(TitleOffset))]
    [NullTerminated]
    [WDeferTo("Strings")]
    public string Title { get; set; } = "";

    [RAtPointer(nameof(ValuesOffset))]
    [RElementCount(nameof(InlineCount))]
    [WDeferTo("Data")]
    public ushort[] Values { get; set; } = [];
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Strings")]
  public sealed partial class NullableSectionPacket : IBinaryConvertible {
    public ushort HeaderId { get; set; }

    [WPointerToOrNull(nameof(OptionalLabel), 0)]
    public uint LabelPtr { get; private set; }

    [RAtPointerOrNull(nameof(LabelPtr), 0)]
    [NullTerminated]
    [WDeferTo("Strings")]
    public string? OptionalLabel { get; set; }
  }

  public interface ISectionUnionPayload : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class TextPayload : ISectionUnionPayload {
    [NullTerminated]
    public string Text { get; set; } = "";
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Payloads")]
  public sealed partial class SectionedUnionEnvelope : IBinaryConvertible {
    public byte Kind { get; private set; }

    [WSizeOfMember(nameof(Payload))]
    public uint PayloadSize { get; private set; }

    [WPointerTo(nameof(Payload))]
    public uint PayloadOffset { get; private set; }

    [RAtPointer(nameof(PayloadOffset))]
    [RScopedSize(nameof(PayloadSize))]
    [WDeferTo("Payloads")]
    [SwitchOn(nameof(Kind))]
    [SwitchCase(3, typeof(TextPayload))]
    public ISectionUnionPayload Payload { get; set; } = new TextPayload();
  }

  [Test]
  public async Task TestOutOfLineSectionsFlushInDeclaredOrderWithPositionScopeAndAlign() {
    var src = new OutOfLineHeaderContainer {
        Title = "Hi",
        Values = [0x1111, 0x2222, 0x3333],
    };

    var bw = new SchemaBinaryWriter();
    // Write 4 leading bytes before container to verify [BasePositionScope] works across sections.
    bw.WriteUInt32(0xDEADBEEF);
    bw.PushBasePositionScope();
    src.Write(bw);
    bw.PopBasePositionScope();
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Header inside [BasePositionScope] is 12 bytes: TitleOffset(4) + ValuesOffset(4) + InlineCount(4) = 12.
    // "Data" writes 3 ushorts = 6 bytes -> local 18.
    // "Strings" writes "Hi\0" (3 bytes) -> local 21.
    // [AlignEnd(16)] aligns relative to [BasePositionScope] (21 -> 32), so 4 + 32 = 36 total bytes.
    Assert.AreEqual(36, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(0xDEADBEEFu, br.ReadUInt32());
    br.PushBasePositionScope();
    var dst = br.ReadNew<OutOfLineHeaderContainer>();
    br.PopBasePositionScope();

    Assert.AreEqual(20, br.Position);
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
  public async Task TestSectionComposesWithSwitchOnAndScopedSize() {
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

    [RAtPointer(nameof(NameOffset))]
    [NullTerminated]
    [WDeferTo("Strings")]
    public string Name { get; set; } = "";
  }

  [BinarySchema]
  [BasePositionScope]
  [WEmitDeferredAtEnd("Strings")]
  public sealed partial class PooledStringEntriesContainer : IBinaryConvertible {
    public ushort Header { get; set; }

    [ElementCount(IntegerType.Byte)]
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
    bw.WriteUInt32(0xCAFEBABE); // outer offset 4 to test [BasePositionScope]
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

    [RAtPointer(nameof(DataOffset))]
    [WDeferTo("Data")]
    public ushort Data { get; set; }
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Payloads")]
  [WEmitDeferredAtEnd("Data")]
  [WEmitDeferredAtEnd("Strings")]
  public sealed partial class MultiLevelEndianArchive : IBinaryConvertible {
    public byte Kind { get; set; }

    [ScopedSize(IntegerType.UInt32)]
    public EntryWithSectionedName Middle { get; set; } = new();

    [WDeferTo("Payloads")]
    public BigEndianGrandChild Inner { get; set; } = new();
  }

  [Test]
  public async Task TestGrandchildSectionPreservesContainerEndiannessAndExcludesScopedSize() {
    var src = new MultiLevelEndianArchive {
        Kind = 7,
        Middle = new EntryWithSectionedName { Tag = 99, Name = "Mid" },
        Inner = new BigEndianGrandChild { Data = 0x1122 },
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 1 (Kind) + 4 (ScopedWrite size of Middle inline = 5) + 5 (Middle: ptr 4 + tag 1)
    // + Payloads (Inner: 4 BE offset) + Data (2 BE: 0x11, 0x22) + Strings ("Mid\0" = 4)
    // = 1 + 4 + 5 + 4 + 2 + 4 = 20 bytes
    Assert.AreEqual(20, bytes.Length);
    // Middle's ScopedSize stored at bytes[1..5] should be 5 (excludes deferred "Mid\0")
    Assert.AreEqual(5u, System.BitConverter.ToUInt32(bytes, 1));
    // Data written BE: 0x11, 0x22 at offsets 14..16
    Assert.AreEqual(0x11, bytes[14]);
    Assert.AreEqual(0x22, bytes[15]);
  }

  [Test]
  public void TestRuntimeUnemittedSectionInsideManualLocalSpaceThrowsInCompleteAndCopyTo() {
    var standalone = new EntryWithSectionedName { Tag = 1, Name = "Orphan" };
    var bw = new SchemaBinaryWriter();
    bw.PushQueueScope("Strings");
    bw.PushBasePositionScope();
    standalone.Write(bw);
    bw.PopBasePositionScope();
    bw.PopAndEmitQueueScope("Strings");

    using var ms = new System.IO.MemoryStream();
    var ex = Assert.Throws<System.InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("Strings", ex!.Message);
  }

  [BinarySchema]
  [BasePositionScope]
  public sealed partial class MidFlushWithFixupCrcEnvelope : IBinaryConvertible {
    [schema.binary.attributes.Ignore]
    private WriterLabel hashStart_;

    [WLogic]
    private void BeginHash_(IBinaryWriter bw) {
      this.hashStart_ = bw.CreateLabel();
      bw.MarkLabel(this.hashStart_);
    }

    [WPointerTo(nameof(BodyText))]
    public uint BodyPtr { get; private set; }

    [RAtPointer(nameof(BodyPtr))]
    [NullTerminated]
    [WDeferTo("Body")]
    public string BodyText { get; set; } = "";

    [WEmitDeferredAt("Body")]
    [WLogic]
    private void EmitCrc_(IBinaryWriter bw) {
      var hashEnd = bw.CreateLabel();
      bw.MarkLabel(hashEnd);
      bw.WriteComputedFixup(
          IntegerType.UInt32,
          this.hashStart_,
          hashEnd,
          span => {
            uint sum = 0;
            foreach (var b in span) {
              sum += b;
            }
            return sum;
          });
    }
  }

  [Test]
  public async Task TestWEmitDeferredAtBeforeWLogicFixupHashesFlushedBody() {
    var src = new MidFlushWithFixupCrcEnvelope {
        BodyText = "AB",
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // BodyPtr(4: value=4) + "AB\0"(3: 'A'=65, 'B'=66, 0) => sum = 4 + 65 + 66 = 135 (0x87)
    CollectionAssert.AreEqual(
        new byte[] {
            4, 0, 0, 0,
            (byte) 'A', (byte) 'B', 0,
            135, 0, 0, 0,
        },
        bytes);
  }

  [BinarySchema]
  [BasePositionScope]
  public sealed partial class MidFlushEnvelope : IBinaryConvertible {
    [WPointerTo(nameof(BodyText))]
    public uint BodyPtr { get; private set; }

    [WPointerTo(nameof(TrailingFooter))]
    public uint FooterPtr { get; private set; }

    [RAtPointer(nameof(BodyPtr))]
    [NullTerminated]
    [WDeferTo("Body")]
    public string BodyText { get; set; } = "";

    [WEmitDeferredAt("Body")]
    [RAtPointer(nameof(FooterPtr))]
    public uint TrailingFooter { get; set; }
  }

  [Test]
  public async Task TestWEmitDeferredAtFlushesQueueBeforeTrailingFooter() {
    var src = new MidFlushEnvelope {
        BodyText = "ABCD",
        TrailingFooter = 0xDEADBEEF,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // BodyPtr(4: value=8) + FooterPtr(4: value=13) + "ABCD\0"(5) + TrailingFooter(4: 0xDEADBEEF) = 17 bytes
    CollectionAssert.AreEqual(
        new byte[] {
            8, 0, 0, 0,
            13, 0, 0, 0,
            (byte) 'A', (byte) 'B', (byte) 'C', (byte) 'D', 0,
            0xEF, 0xBE, 0xAD, 0xDE,
        },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<MidFlushEnvelope>();
    Assert.AreEqual(8u, dst.BodyPtr);
    Assert.AreEqual(13u, dst.FooterPtr);
    Assert.AreEqual("ABCD", dst.BodyText);
    Assert.AreEqual(0xDEADBEEFu, dst.TrailingFooter);
  }

  public enum ArchiveSection : ushort {
    Body = 0x100,
    Strings = 0x200,
  }

  [BinarySchema]
  [WEmitDeferredAtEnd(ArchiveSection.Strings)]
  public sealed partial class EnumQueuedArchive : IBinaryConvertible {
    [ProvideToContext(ArchiveSection.Body)]
    public byte ProvidedVersion { get; set; }

    [WPointerTo(nameof(FirstName))]
    public uint FirstNameAbsOffset { get; private set; }

    [WPointerTo(nameof(FirstBody))]
    public uint FirstBodyAbsOffset { get; private set; }

    [WPointerTo(nameof(SecondBody), BaseQueue = ArchiveSection.Body)]
    public uint SecondBodyRelOffset { get; private set; }

    [WPointerTo(nameof(TrailingTag))]
    public uint TrailingOffset { get; private set; }

    [RAtPointer(nameof(FirstNameAbsOffset))]
    [NullTerminated]
    [WDeferTo(ArchiveSection.Strings)]
    public string FirstName { get; set; } = "";

    [RAtPointer(nameof(FirstBodyAbsOffset))]
    [WDeferTo(ArchiveSection.Body)]
    public DeferredItem FirstBody { get; set; } = new();

    [RAtPointer(nameof(SecondBodyRelOffset), Base = nameof(FirstBodyAbsOffset))]
    [WDeferTo(ArchiveSection.Body)]
    public DeferredItem SecondBody { get; set; } = new();

    [WEmitDeferredAt(ArchiveSection.Body)]
    [RAtPointer(nameof(TrailingOffset))]
    public byte TrailingTag { get; set; }
  }

  [BinarySchema]
  public sealed partial class DeferredItem : IBinaryConvertible {
    [InjectFromContext(ArchiveSection.Body)]
    public byte Version { get; set; }

    public ushort Magic { get; set; }
  }

  [Test]
  public async Task TestEnumKeyedQueueAndBaseQueueAndDeferredProvidedRoundTrip() {
    var src = new EnumQueuedArchive {
        ProvidedVersion = 42,
        FirstName = "HI",
        FirstBody = { Version = 42, Magic = 0x1122 },
        SecondBody = { Version = 42, Magic = 0x3344 },
        TrailingTag = 0x99,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<EnumQueuedArchive>();
    Assert.AreEqual(42, dst.ProvidedVersion);
    Assert.AreEqual("HI", dst.FirstName);
    Assert.AreEqual(42, dst.FirstBody.Version);
    Assert.AreEqual(0x1122, dst.FirstBody.Magic);
    Assert.AreEqual(42, dst.SecondBody.Version);
    Assert.AreEqual(0x3344, dst.SecondBody.Magic);
    Assert.AreEqual(2u, dst.SecondBodyRelOffset);
    Assert.AreEqual(0x99, dst.TrailingTag);
  }
}

