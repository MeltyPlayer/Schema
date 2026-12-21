using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class PositionScopeAttributeTests {
  [BinarySchema]
  public partial class ParentImpl : IBinaryConvertible {
    [WSizeOfMember(nameof(Data))]
    private uint size_;

    [RScopedSize(nameof(size_))]
    public Child Data { get; } = new();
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

  [BinarySchema]
  public partial class TweakHeaderChunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 4)]
    public uint Size { get; private set; }

    [RScopedSize(nameof(Size), IncludedHeaderBytes = 4)]
    public TweakPayload Data { get; set; } = new();
  }

  [Test]
  public async Task TestSizedChunkAppliesIncludedHeaderBytesOnWrite() {
    var chunk = new TweakHeaderChunk { Data = new TweakPayload() };
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    chunk.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // Payload is 6 bytes, IncludedHeaderBytes is 4 => written header size is 10.
    Assert.AreEqual(10u, BitConverter.ToUInt32(bytes, 0));

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var readChunk = new TweakHeaderChunk();
    readChunk.Read(br);
    Assert.AreEqual(10u, readChunk.Size);
    Assert.AreEqual(0x12345678u, readChunk.Data.Value);
    Assert.AreEqual(0xABCD, readChunk.Data.Extra);
  }

  [BinarySchema]
  [BasePositionScope]
  public partial class ConstantOffsetHeader : IBinaryDeserializable {
    public uint Magic { get; set; }

    [RAtPointer(0x10)]
    public int ValueAt0x10 { get; set; }

    [RAtPointer(0x04)]
    public short ValueAt0x04 { get; set; }
  }

  [Test]
  public void TestConstantOffsetRAtPositionRespectsPositionScope() {
    var data = new byte[0x20];
    // Prefix 4 dummy bytes so container starts at 0x04 (BasePositionScope base = 0x04)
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