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
    public AutoUInt32SizedSection<Child> Child { get; } = new();
  }

  [BinarySchema]
  [PositionOrigin]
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
  public async Task TestPassThruUInt32SizedSectionAppliesTweakSizeOnWrite() {
    var section = new PassThruUInt32SizedSection<TweakPayload>(new TweakPayload(), tweakSize: -4);
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    section.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // Payload is 6 bytes, tweakSize is -4 => written header size is 6 - (-4) = 10.
    Assert.AreEqual(10u, section.Size);

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var readSection = new PassThruUInt32SizedSection<TweakPayload>(new TweakPayload(), tweakSize: -4);
    readSection.Read(br);
    Assert.AreEqual(10u, readSection.Size);
    Assert.AreEqual(0x12345678u, readSection.Data.Value);
    Assert.AreEqual(0xABCD, readSection.Data.Extra);
  }
}