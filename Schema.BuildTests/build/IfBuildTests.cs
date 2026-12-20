using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class IfBuildTests {
  [BinarySchema]
  public partial class AlignedContainer : IBinaryConvertible {
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class AlignWithIfWrapper : IBinaryConvertible {
    [If(IntegerType.Byte)]
    [AlignStart(4)]
    public AlignedContainer? AlignedImmediate { get; set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool Flag { get; private set; }

    public AlignWithIfWrapper SetFlag(bool value) {
      this.Flag = value;
      return this;
    }

    [RIf(nameof(Flag))]
    [AlignStart(4)]
    public AlignedContainer? AlignedOther { get; set; }
  }

  [Test]
  public async Task TestNullSkipsAlignStart() {
    var wrapper = new AlignWithIfWrapper {
        AlignedImmediate = null,
        AlignedOther = null,
    }.SetFlag(false);

    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(new byte[] { 0, 0 }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<AlignWithIfWrapper>();
    Assert.IsNull(read.AlignedImmediate);
    Assert.IsFalse(read.Flag);
    Assert.IsNull(read.AlignedOther);

    await BinarySchemaAssert.WritesAndReadsIdentically(wrapper);
  }

  [Test]
  public async Task TestTrueValuesAlignAndRoundTrip() {
    var wrapper = new AlignWithIfWrapper {
        AlignedImmediate = new AlignedContainer { Value = 0x11223344 },
        AlignedOther = new AlignedContainer { Value = 0x55667788 },
    }.SetFlag(true);

    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        new byte[] {
            1, 0, 0, 0,
            0x44, 0x33, 0x22, 0x11,
            1, 0, 0, 0,
            0x88, 0x77, 0x66, 0x55,
        },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<AlignWithIfWrapper>();
    Assert.AreEqual(0x11223344, read.AlignedImmediate?.Value);
    Assert.IsTrue(read.Flag);
    Assert.AreEqual(0x55667788, read.AlignedOther?.Value);
  }

  [System.Flags]
  public enum PacketMask : uint {
    None = 0,
    HasExtra = 1 << 2,
  }

  public enum SchemaVer : byte {
    V1 = 1,
    V2 = 2,
    V3 = 3,
  }

  [BinarySchema]
  public partial class VersionedAndFlaggedPacket : IBinaryConvertible {
    [WHasValue(nameof(OptionalName))]
    public byte HasNameFlag { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool OmitTag { get; private set; }

    public PacketMask Mask { get; private set; }
    public SchemaVer Version { get; private set; }

    public VersionedAndFlaggedPacket SetHeaders(
        bool omitTag,
        PacketMask mask,
        SchemaVer version) {
      this.OmitTag = omitTag;
      this.Mask = mask;
      this.Version = version;
      return this;
    }

    [RIf(nameof(HasNameFlag), IfCompare.NotEqual, 0)]
    [NullTerminated]
    public string? OptionalName { get; set; }

    [RIfNot(nameof(OmitTag))]
    public ushort? Tag { get; set; }

    [RIfFlag(nameof(Mask), PacketMask.HasExtra)]
    public uint? ExtraValue { get; set; }

    [RIf(nameof(Version), IfCompare.GreaterOrEqual, SchemaVer.V2)]
    public uint? V2Payload { get; set; }
  }

  [Test]
  public async Task TestConditionalShortcutsAndWHasValueRoundTrip() {
    var present = new VersionedAndFlaggedPacket {
        OptionalName = "hi",
        Tag = 0x1234,
        ExtraValue = 0xCAFEBABE,
        V2Payload = 0x99887766,
    }.SetHeaders(false, PacketMask.HasExtra, SchemaVer.V3);

    var bw = new SchemaBinaryWriter();
    present.Write(bw);
    var presentBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(presentBytes));
    var readPresent = br.ReadNew<VersionedAndFlaggedPacket>();
    Assert.AreEqual(1, readPresent.HasNameFlag);
    Assert.AreEqual("hi", readPresent.OptionalName);
    Assert.AreEqual((ushort) 0x1234, readPresent.Tag);
    Assert.AreEqual(0xCAFEBABEu, readPresent.ExtraValue);
    Assert.AreEqual(0x99887766u, readPresent.V2Payload);

    var absent = new VersionedAndFlaggedPacket {
        OptionalName = null,
        Tag = 999,
        ExtraValue = 999,
        V2Payload = 999,
    }.SetHeaders(true, PacketMask.None, SchemaVer.V1);

    var bwAbsent = new SchemaBinaryWriter();
    absent.Write(bwAbsent);
    var absentBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwAbsent);

    using var brAbsent = new SchemaBinaryReader(new MemoryStream(absentBytes));
    var readAbsent = brAbsent.ReadNew<VersionedAndFlaggedPacket>();
    Assert.AreEqual(0, readAbsent.HasNameFlag);
    Assert.IsNull(readAbsent.OptionalName);
    Assert.IsNull(readAbsent.Tag);
    Assert.IsNull(readAbsent.ExtraValue);
    Assert.IsNull(readAbsent.V2Payload);

    await BinarySchemaAssert.WritesAndReadsIdentically(present);
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new VersionedAndFlaggedPacket {
            OptionalName = null,
            Tag = null,
            ExtraValue = null,
            V2Payload = null,
        }.SetHeaders(true, PacketMask.None, SchemaVer.V1));
  }
}
