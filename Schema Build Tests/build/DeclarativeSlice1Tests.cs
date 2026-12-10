using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;


namespace build;

internal partial class DeclarativeSlice1Tests {
  [BinarySchema]
  public partial class WriteLogicAndPadStartTarget : IBinaryConvertible {
    public ushort First { get; set; }

    [PadStart(4)]
    [Ignore]
    private byte unusedMarker_;

    [PadStart(3)]
    public byte Second { get; set; }

    [Ignore]
    public byte ExtraTag { get; set; }

    [ReadLogic]
    private void ReadExtra_(IBinaryReader br) => this.ExtraTag = br.ReadByte();

    [WriteLogic]
    private void WriteExtra_(IBinaryWriter bw) => bw.WriteByte(this.ExtraTag);
  }

  [BinarySchema]
  [LocalPositions]
  public partial class ConstantOffsetHeader : IBinaryDeserializable {
    public uint Magic { get; set; }

    [RAtPosition(0x10)]
    public int ValueAt0x10 { get; set; }

    [RAtPosition(0x04)]
    public short ValueAt0x04 { get; set; }
  }

  [Test]
  public async Task TestWriteLogicAndPadStartRoundTrip() {
    var src = new WriteLogicAndPadStartTarget {
        First = 0x1122,
        Second = 0x33,
        ExtraTag = 0x77,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 2 bytes First + 3 zero bytes + 1 byte Second + 1 byte ExtraTag = 7 bytes
    Assert.AreEqual(7, bytes.Length);
    CollectionAssert.AreEqual(new byte[] { 0, 0, 0 }, bytes[2..5]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<WriteLogicAndPadStartTarget>();
    Assert.AreEqual(0x1122, dst.First);
    Assert.AreEqual(0x33, dst.Second);
    Assert.AreEqual(0x77, dst.ExtraTag);
  }

  [Test]
  public void TestConstantOffsetRAtPositionRespectsLocalPositions() {
    var data = new byte[0x20];
    // Prefix 4 dummy bytes so container starts at 0x04 (LocalPositions base = 0x04)
    // Container + 0x04 => stream 0x08 -> short 0x0102
    data[0x08] = 0x02;
    data[0x09] = 0x01;
    // Container + 0x10 => stream 0x14 -> int 0x11223344
    data[0x14] = 0x44;
    data[0x15] = 0x33;
    data[0x16] = 0x22;
    data[0x17] = 0x11;

    using var br = new SchemaBinaryReader(new MemoryStream(data));
    br.Position = 4;
    var header = br.ReadNew<ConstantOffsetHeader>();
    Assert.AreEqual(0x0102, header.ValueAt0x04);
    Assert.AreEqual(0x11223344, header.ValueAt0x10);
  }
}

