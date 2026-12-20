using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class RemainingAttributesRoundTripTests {
  [BinarySchema]
  public partial struct ByteSizedStruct : IBinaryConvertible {
    public ushort Id { get; set; }
    public byte Flags { get; set; }
  }

  [BinarySchema]
  public partial class SequenceByteCountPacket : IBinaryConvertible {
    [SequenceByteCount(IntegerType.UInt16)]
    public int[] Ints { get; set; } = [];

    [SequenceByteCount<byte>]
    public List<ByteSizedStruct> Items { get; } = [];

    [SequenceByteCount(8)]
    public ushort[] FixedFourShorts { get; set; } = [];
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("deferred")]
  public partial class PointerTableWriter : IBinaryConvertible {
    [WElementCountOf(nameof(Values))]
    private byte count_;

    [RElementCount(nameof(count_))]
    [PointersToElements(IntegerType.UInt32)]
    [WDeferTo("deferred")]
    public int[] Values { get; set; } = [];
  }

  [BinarySchema]
  public partial class PointerTableReaderOnly : IBinaryDeserializable {
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [RPointersToElements(IntegerType.UInt32)]
    public int[] Values { get; set; } = [];
  }

  [BinarySchema]
  public partial class GenericPointerTableReaderOnly : IBinaryDeserializable {
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [RPointersToElements<uint>]
    public int[] Values { get; set; } = [];
  }

  [BinarySchema]
  public partial class StreamSizeHeaderPacket : IBinaryConvertible {
    [WSizeOfStream]
    public uint TotalBytes { get; set; }

    [WSizeOfStream(BytesPerUnit = 4, IncludedHeaderBytes = -4)]
    public ushort BodyWords { get; set; }

    public ushort Flags { get; set; }
    public uint PayloadA { get; set; }
    public uint PayloadB { get; set; }
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestSequenceByteCountAndGenericRoundTrip(Endianness endianness) {
    var src = new SequenceByteCountPacket {
        Ints = [10, -20, 300],
        FixedFourShorts = [1, 2, 3, 4],
    };
    src.Items.Add(new ByteSizedStruct { Id = 0x1234, Flags = 0x55 });
    src.Items.Add(new ByteSizedStruct { Id = 0xABCD, Flags = 0xAA });

    await BinarySchemaAssert.WritesAndReadsIdentically(src, endianness);
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestRPointersToElementsAndGenericRoundTrip(Endianness endianness) {
    var writerModel = new PointerTableWriter { Values = [111, -222, 333] };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        writerModel,
        endianness,
        assertExactLength: false);

    using var bw = new SchemaBinaryWriter(endianness);
    writerModel.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using (var br = new SchemaBinaryReader(bytes, endianness)) {
      var readOnly = br.ReadNew<PointerTableReaderOnly>();
      CollectionAssert.AreEqual(writerModel.Values, readOnly.Values);
    }

    using (var brGen = new SchemaBinaryReader(bytes, endianness)) {
      var readOnlyGen = brGen.ReadNew<GenericPointerTableReaderOnly>();
      CollectionAssert.AreEqual(writerModel.Values, readOnlyGen.Values);
    }
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestWSizeOfStreamHeaderAndRoundTrip(Endianness endianness) {
    // 4 (TotalBytes) + 2 (BodyWords) + 2 (Flags) + 4 (PayloadA) + 4 (PayloadB) = 16 bytes
    var src = new StreamSizeHeaderPacket {
        Flags = 0x7788,
        PayloadA = 0x11223344,
        PayloadB = 0x55667788,
    };

    using var bw = new SchemaBinaryWriter(endianness);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(16, bytes.Length);

    using var br = new SchemaBinaryReader(bytes, endianness);
    var decoded = br.ReadNew<StreamSizeHeaderPacket>();
    Assert.AreEqual(16u, decoded.TotalBytes);
    Assert.AreEqual((ushort) 3, decoded.BodyWords); // (16 - 4) / 4 = 3
    Assert.AreEqual(src.Flags, decoded.Flags);
    Assert.AreEqual(src.PayloadA, decoded.PayloadA);
    Assert.AreEqual(src.PayloadB, decoded.PayloadB);

    await BinarySchemaAssert.WritesAndReadsIdentically(decoded, endianness);
  }
}

