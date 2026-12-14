using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.testing;


namespace build;

internal partial class InitPropertyTests {
  [BinarySchema]
  public partial class InitPropertyWrapper : IBinaryConvertible<InitPropertyWrapper> {
    public uint Magic { get; init; } = 0x11223344;
    public byte Payload { get; set; }
  }

  [Test]
  public async Task TestInitOnlyPropertyRoundTrip() {
    var wrapper = new InitPropertyWrapper { Magic = 0xDEADBEEFU, Payload = 0x5A };
    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = InitPropertyWrapper.ReadNew(br);
    Assert.AreEqual(0xDEADBEEFU, read.Magic);
    Assert.AreEqual(0x5A, read.Payload);
  }
}

