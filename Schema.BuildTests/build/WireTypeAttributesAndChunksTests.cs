using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types.data;


namespace build;

internal partial class WireTypeAttributesAndChunksTests {
  [BinarySchema]
  [BigEndian]
  public partial class GenericAttributePacket : IBinaryConvertible {
    [IntegerFormat<ushort>]
    public int WireId { get; set; }

    [NumberFormat<Half>]
    public float HalfWeight { get; set; }

    [IntegerFormat(typeof(byte))]
    public bool Enabled { get; set; }

    [LittleEndian]
    [If<byte>]
    public ushort? OptionalCode { get; set; }

    [CharCount<byte>]
    public string Label { get; set; } = "";

    [ElementCount<byte>]
    public byte[] Bytes { get; set; } = [];

    public GenericBitField Flags { get; set; }
  }

  [BitFieldSchema<ushort>]
  [BigEndian]
  public partial struct GenericBitField : IBinaryConvertible {
    [Bits(4)]
    public partial byte Channel { get; set; }

    [Bits(1)]
    public partial bool Active { get; set; }

    [PadBits(1)]
    [Bits(10)]
    public partial ushort Reserved { get; set; }
  }

  public sealed class SampleMagicChunk : IMagicChunk<GenericBitField> {
    public string Magic => "TEST";
    public GenericBitField Data { get; set; }

    public void Read(IBinaryReader br) {
      br.AssertString(this.Magic);
      var data = this.Data;
      data.Read(br);
      this.Data = data;
    }

    public void Write(IBinaryWriter bw) {
      bw.WriteString(this.Magic);
      this.Data.Write(bw);
    }
  }

  [Test]
  public async Task TestGenericAttributesBigEndianAndBitFieldRoundTrip() {
    var src = new GenericAttributePacket {
        WireId = 0x1234,
        HalfWeight = 1.5f,
        Enabled = true,
        OptionalCode = 0x5678,
        Label = "hi",
        Bytes = [0xAA, 0xBB, 0xCC],
        Flags = new GenericBitField { Channel = 9, Active = true, Reserved = 42 },
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var raw = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(raw, Endianness.LittleEndian);
    var dst = new GenericAttributePacket();
    dst.Read(br);

    Assert.AreEqual(0x1234, dst.WireId);
    Assert.AreEqual(1.5f, dst.HalfWeight);
    Assert.IsTrue(dst.Enabled);
    Assert.AreEqual((ushort) 0x5678, dst.OptionalCode);
    Assert.AreEqual("hi", dst.Label);
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB, 0xCC }, dst.Bytes);
    Assert.AreEqual(9, dst.Flags.Channel);
    Assert.IsTrue(dst.Flags.Active);
    Assert.AreEqual(42, dst.Flags.Reserved);
  }

  [Test]
  public async Task TestSizedChunk32AndIMagicChunkRoundTrip() {
    var defaultChunk = new SizedChunk32<GenericBitField>();
    defaultChunk.Data = new GenericBitField { Channel = 5, Active = true };
    Assert.AreEqual((ushort) 0, defaultChunk.Size);

    await BinarySchemaAssert.WritesAndReadsIdentically(defaultChunk);
    var bw1 = new SchemaBinaryWriter(Endianness.LittleEndian);
    defaultChunk.Write(bw1);
    var raw1 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw1);
    using var br1 = new SchemaBinaryReader(raw1, Endianness.LittleEndian);
    var roundTrippedDefault = new SizedChunk32<GenericBitField>();
    roundTrippedDefault.Read(br1);
    Assert.AreEqual(2u, roundTrippedDefault.Size);
    Assert.AreEqual(5, roundTrippedDefault.Data.Channel);
    Assert.IsTrue(roundTrippedDefault.Data.Active);

    var magic = new SampleMagicChunk {
        Data = new GenericBitField { Channel = 7, Active = false },
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(magic);
    var bw2 = new SchemaBinaryWriter(Endianness.LittleEndian);
    magic.Write(bw2);
    var raw2 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw2);
    using var br2 = new SchemaBinaryReader(raw2, Endianness.LittleEndian);
    var roundTrippedMagic = new SampleMagicChunk();
    roundTrippedMagic.Read(br2);
    Assert.AreEqual("TEST", roundTrippedMagic.Magic);
    Assert.AreEqual(7, roundTrippedMagic.Data.Channel);
    Assert.IsFalse(roundTrippedMagic.Data.Active);
  }

  public enum PacketTag : ushort { ALPHA = 1, BETA = 2 }

  [BinarySchema]
  public partial class AlphaPayload : IBinaryConvertible {
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class BetaPayload : IBinaryConvertible {
    public byte ByteVal { get; set; }
  }

  [BinarySchema]
  [Chunks<PacketTag>(IntegerType.UInt16, Align = 4)]
  public partial class GenericChunkLoopContainer : IBinaryConvertible {
    [ChunkCase(PacketTag.ALPHA)]
    public partial AlphaPayload? Alpha { get; }

    [ChunkCase(PacketTag.BETA)]
    public partial IReadOnlyList<BetaPayload> Betas { get; }
  }

  [BinarySchema]
  public partial class GenericSwitchAndInnerHost : IBinaryConvertible {
    [WElementCountOf(nameof(Items))]
    private byte count_;

    [RElementCount(nameof(count_))]
    [SwitchOnElements<PacketTag>(SizeType = IntegerType.UInt16)]
    [SwitchCase(PacketTag.ALPHA, typeof(AlphaPayload))]
    [SwitchCase(PacketTag.BETA, typeof(BetaPayload))]
    public IBinaryConvertible[] Items { get; set; } = [];

    [ElementCount<byte>]
    [InnerElementCount<byte>]
    public short[][] Matrix { get; set; } = [];

    [ElementCount<byte>]
    [InnerCharCount<byte>]
    public string[] Names { get; set; } = [];
  }

  [Test]
  public async Task TestChunkLoopSwitchOnElementsAndInnerGenericAttributesRoundTrip() {
    var chunkContainer = new GenericChunkLoopContainer();
    chunkContainer.AddChunk(new AlphaPayload { Value = 0x11223344 });
    chunkContainer.AddChunk(new BetaPayload { ByteVal = 7 });
    chunkContainer.AddChunk(new BetaPayload { ByteVal = 9 });
    await BinarySchemaAssert.WritesAndReadsIdentically(chunkContainer);

    var host = new GenericSwitchAndInnerHost {
        Items = [new BetaPayload { ByteVal = 42 }, new AlphaPayload { Value = -99 }],
        Matrix = [[1, 2], [3]],
        Names = ["one", "two"],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(host);
  }
}
