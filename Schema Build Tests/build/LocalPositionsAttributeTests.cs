using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types.data;


namespace build;

internal partial class PositionScopeAttributeTests {
  [BinarySchema]
  public partial class ParentImpl : IBinaryConvertible {
    public SizedChunk32<Child> Child { get; } = new();
  }

  [BinarySchema]
  [BasePositionScope]
  public partial class Child : IBinaryConvertible {
    [WPointerTo(nameof(Field))]
    private byte fieldPointer_ = 1;

    [RAtPointer(nameof(fieldPointer_))]
    public uint Field { get; set; } = 3;
  }


  [Test]
  public async Task TestPointerToThroughParent() {
    var parent = new ParentImpl();
    await BinarySchemaAssert.WritesAndReadsIdentically(
        parent,
        assertExactLength: false);
  }

  [BinarySchema]
  public partial class TweakPayload : IBinaryConvertible {
    public uint Value { get; set; } = 0x12345678;
    public ushort Extra { get; set; } = 0xABCD;
  }

  [Test]
  public async Task TestSizedChunk32AppliesIncludedHeaderBytesOnWrite() {
    var chunk = new SizedChunk32<TweakPayload>(new TweakPayload(), includedHeaderBytes: 4);
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    chunk.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // Payload is 6 bytes, includedHeaderBytes is 4 => written header size is 6 + 4 = 10.
    Assert.AreEqual(10u, chunk.Size);

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var readChunk = new SizedChunk32<TweakPayload>(new TweakPayload(), includedHeaderBytes: 4);
    readChunk.Read(br);
    Assert.AreEqual(10u, readChunk.Size);
    Assert.AreEqual(0x12345678u, readChunk.Data.Value);
    Assert.AreEqual(0xABCD, readChunk.Data.Extra);
  }
}