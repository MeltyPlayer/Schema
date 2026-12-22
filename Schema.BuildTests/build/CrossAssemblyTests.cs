using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types;
using schema.binary.types.data;


namespace build;

internal partial class CrossAssemblyTests {
  [BinarySchema]
  public partial class ExternalMemberPointerAndSizeConsumer : IBinarySerializable {
    [WPointerTo(nameof(External.Payload))]
    public uint PayloadOffset { get; private set; }

    [WSizeOfMember(nameof(External.Payload))]
    public uint PayloadSize { get; private set; }

    [WPointerTo(nameof(External.Footer))]
    public uint FooterOffset { get; private set; }

    public ExternalPayloadContainer External { get; } = new();
  }

  [BinarySchema]
  public partial class ExternalSectionWrapper : IBinaryConvertible {
    [WSizeOfMember(nameof(Data))]
    private uint size_;

    [RScopedSize(nameof(size_))]
    public ExternalParentContainer Data { get; } = new();
  }

  [BinarySchema]
  public partial class ExternalSectionConsumer : IBinarySerializable {
    [WPointerTo(nameof(Section.Data))]
    public uint SectionDataPtr { get; private set; }

    [WSizeOfMember(nameof(Section.Data))]
    public uint SectionDataSize { get; private set; }

    public ExternalSectionWrapper Section { get; } = new();
  }

  [Test]
  public async Task TestPointerAndSizeOfMemberInPrecompiledExternalAssembly() {
    var consumer = new ExternalMemberPointerAndSizeConsumer();
    consumer.External.Header = 0x1234;
    consumer.External.Payload = [0xAA, 0xBB, 0xCC];
    consumer.External.Footer = 0xDEADBEEF;

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    consumer.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 0..12: ptrs/size (12 bytes)
    // 12..14: Header (0x1234)
    // 14: Payload length (3)
    // 15..18: Payload elements ([0xAA, 0xBB, 0xCC]) -> offset 15, size 3
    // 18..22: Footer (0xDEADBEEF) -> offset 18
    CollectionAssert.AreEqual(
        new byte[] {
            15, 0, 0, 0,
            3, 0, 0, 0,
            18, 0, 0, 0,
            0x34, 0x12,
            3,
            0xAA, 0xBB, 0xCC,
            0xEF, 0xBE, 0xAD, 0xDE,
        },
        bytes);

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.AreEqual(15u, br.ReadUInt32());
    Assert.AreEqual(3u, br.ReadUInt32());
    Assert.AreEqual(18u, br.ReadUInt32());
    var parsedExternal = br.ReadNew<ExternalPayloadContainer>();
    Assert.AreEqual(0x1234, parsedExternal.Header);
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB, 0xCC }, parsedExternal.Payload);
    Assert.AreEqual(0xDEADBEEFu, parsedExternal.Footer);
    Assert.AreEqual(bytes.Length, br.Position);
  }

  [Test]
  public async Task TestGenericSectionInPrecompiledExternalAssemblyTracksMembers() {
    var consumer = new ExternalSectionConsumer();
    consumer.Section.Data.BaseMarker = 0x11223344;
    consumer.Section.Data.SharedData = [5, 6];

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    consumer.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 0..8: SectionDataPtr, SectionDataSize
    // 8..12: Section.size_ = 7
    // 12..19: Section.Data (4 + 1 + 2 = 7)
    CollectionAssert.AreEqual(
        new byte[] {
            12, 0, 0, 0,
            7, 0, 0, 0,
            7, 0, 0, 0,
            0x44, 0x33, 0x22, 0x11,
            2,
            5, 6,
        },
        bytes);
  }
}
