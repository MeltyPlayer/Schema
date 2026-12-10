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
  [WEmitSectionAtEnd("Data", 8)]
  [WEmitSectionAtEnd("Strings", 4)]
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
  public sealed partial class NullableSectionPacket : IBinaryConvertible {
    public ushort HeaderId { get; set; }

    [WPointerToOrNull(nameof(OptionalLabel), 0)]
    public uint LabelPtr { get; private set; }

    [RAtPositionOrNull(nameof(LabelPtr), 0)]
    [NullTerminatedString]
    [WAddToSection("Strings", 4)]
    public string? OptionalLabel { get; set; }
  }

  public interface ISectionUnionPayload : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class TextPayload : ISectionUnionPayload {
    [NullTerminatedString]
    public string Text { get; set; } = "";
  }

  [BinarySchema]
  [WEmitSectionAtEnd("Payloads", 8)]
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
    // 6 header bytes -> aligned to 4 = 8 -> "ok\0" = 11 bytes
    Assert.AreEqual(11, nonNullBytes.Length);

    using (var brNonNull = new SchemaBinaryReader(new MemoryStream(nonNullBytes))) {
      var dstNonNull = brNonNull.ReadNew<NullableSectionPacket>();
      Assert.AreEqual(77, dstNonNull.HeaderId);
      Assert.AreEqual(8u, dstNonNull.LabelPtr);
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
    // "Payloads" Align(8) -> offset 16, writes "abc\0" (4 bytes) -> total 20 bytes
    Assert.AreEqual(20, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SectionedUnionEnvelope>();

    Assert.AreEqual(3, dst.Kind);
    Assert.AreEqual(4u, dst.PayloadSize);
    Assert.AreEqual(16u, dst.PayloadOffset);
    Assert.IsInstanceOf<TextPayload>(dst.Payload);
    Assert.AreEqual("abc", ((TextPayload) dst.Payload).Text);
  }
}

