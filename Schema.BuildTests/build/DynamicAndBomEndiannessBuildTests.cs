using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class DynamicAndBomEndiannessBuildTests {
  [BinarySchema]
  [BomEndianness]
  public partial class ContainerBomPacket : IBinaryConvertible {
    public uint Value { get; set; }
    public ushort Tag { get; set; }
  }

  [BinarySchema]
  [Magic("BMD3")]
  [Endianness(nameof(Order))]
  public partial class HeaderOrderPacket : IBinaryConvertible {
    [BomEndianness]
    public Endianness Order { get; set; }

    public uint Payload { get; set; }
  }

  [BinarySchema]
  public partial class DynamicMemberOrderPacket : IBinaryConvertible {
    [IntegerFormat(IntegerType.Byte)]
    public bool IsBig { get; set; }

    [Endianness(nameof(IsBig))]
    public uint Value { get; set; }

    [BomEndianness(0x1234)]
    public ushort CustomBom { get; set; }

    [Endianness(nameof(CustomBom))]
    public uint CustomValue { get; set; }
  }

  [Test]
  public async Task TestContainerBomPacketBigAndLittleEndian() {
    var model = new ContainerBomPacket { Value = 0x11223344, Tag = 0x5566 };

    foreach (var endianness in new[] { Endianness.BigEndian, Endianness.LittleEndian }) {
      var bw = new SchemaBinaryWriter(endianness);
      model.Write(bw);
      var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
      Assert.AreEqual(8, bytes.Length);
      Assert.AreEqual(endianness == Endianness.BigEndian ? 0xFE : 0xFF, bytes[0]);
      Assert.AreEqual(endianness == Endianness.BigEndian ? 0xFF : 0xFE, bytes[1]);

      // Pass opposite outer endianness on reader to verify BOM overrides it!
      using var br = new SchemaBinaryReader(bytes, endianness.GetOpposite());
      var parsed = br.ReadNew<ContainerBomPacket>();
      Assert.AreEqual(0x11223344u, parsed.Value);
      Assert.AreEqual(0x5566, parsed.Tag);

      await BinarySchemaAssert.WritesAndReadsIdentically(model, endianness);
    }

    byte[] badBom = [0x12, 0x34, 0, 0, 0, 1, 0, 2];
    using var badReader = new SchemaBinaryReader(badBom);
    Assert.Throws<InvalidDataException>(() => badReader.ReadNew<ContainerBomPacket>());
  }

  [Test]
  public async Task TestHeaderBomAndMemberDynamicEndiannessRoundTrip() {
    var headerBe = new HeaderOrderPacket { Order = Endianness.BigEndian, Payload = 0xAABBCCDD };
    await BinarySchemaAssert.WritesAndReadsIdentically(headerBe);

    var headerLe = new HeaderOrderPacket { Order = Endianness.LittleEndian, Payload = 0x11223344 };
    await BinarySchemaAssert.WritesAndReadsIdentically(headerLe);

    var dynBe = new DynamicMemberOrderPacket {
        IsBig = true,
        Value = 0x01020304,
        CustomBom = 0x1234,
        CustomValue = 0x55667788,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(dynBe);

    var dynLe = new DynamicMemberOrderPacket {
        IsBig = false,
        Value = 0x01020304,
        CustomBom = 0x3412,
        CustomValue = 0x55667788,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(dynLe);
  }
}

