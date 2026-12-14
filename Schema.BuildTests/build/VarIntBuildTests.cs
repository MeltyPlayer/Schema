using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class VarIntBuildTests {
  [BinarySchema]
  public partial class ZigZagPacket : IBinaryConvertible {
    [NumberFormat(NumberType.ZigZag32)]
    public int SignedDelta32 { get; set; }

    [IntegerFormat(IntegerType.ZigZag64)]
    public long SignedDelta64 { get; set; }

    [IntegerFormat(IntegerType.ZigZag32)]
    [ElementCount(IntegerType.Byte)]
    public int[] Values { get; set; } = [];
  }

  [Test]
  public async Task TestZigZagPacketRoundTrip() {
    var model = new ZigZagPacket {
        SignedDelta32 = -123456,
        SignedDelta64 = long.MinValue,
        Values = [0, -1, 1, -2, 2, int.MinValue, int.MaxValue],
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    Assert.AreEqual(0x80, bytes[0] & 0x80);
    await BinarySchemaAssert.WritesAndReadsIdentically(model);
  }
}

