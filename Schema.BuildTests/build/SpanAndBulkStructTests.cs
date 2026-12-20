using System.Buffers;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types.color;
using schema.binary.types.data;
using schema.binary.types.math;

namespace build;

internal partial class SpanAndBulkStructTests {
  [BinarySchema]
  [Magic("SPN3")]
  public partial class SpanHeaderClass : IBinaryConvertible {
    public uint Version { get; set; }
    public ushort Flags { get; set; }
    public byte Mode { get; set; }
    public float Scale { get; set; }

    [AssertBytes(0xAA, 0xBB)]
    public int Tail { get; set; }
  }

  [BinarySchema]
  [BigEndian]
  public partial struct PackedBigEndianStruct : IBinaryConvertible {
    public uint Id { get; set; }
    public ushort Type { get; set; }
    public ushort Reserved { get; set; }
  }

  [BinarySchema]
  public partial struct PaddedStruct : IBinaryConvertible {
    public uint A { get; set; }
    public byte B { get; set; }
  }

  [BinarySchema]
  public partial class BulkArrayContainer : IBinaryConvertible {
    [ElementCount(IntegerType.Int32)]
    public PackedBigEndianStruct[] BeItems { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public PaddedStruct[] PaddedItems { get; set; } = [];

    [BigEndian]
    [ElementCount(IntegerType.Int32)]
    public FourCc[] Tags { get; set; } = [];

    [BigEndian]
    [ElementCount(IntegerType.Int32)]
    public Rgb565[] Palette { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public Matrix3x4[] Matrices { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public Rgba32[] Colors { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public Vector3i[] Vectors { get; set; } = [];
  }

  [BinarySchema]
  public partial class ConstantFixupPointersPacket : IBinaryConvertible {
    [RPosition]
    public long HeaderStart { get; private set; }

    [WPointerTo(nameof(Payload), SelfRelative = true)]
    public uint SelfRelPtr { get; private set; }

    [WPointerTo(nameof(Payload), Base = nameof(HeaderStart))]
    public uint BaseRelPtr { get; private set; }

    [WSizeOfMember(nameof(Payload))]
    public uint PayloadSize { get; private set; }

    public uint Payload { get; set; }
  }

  [Test]
  public async Task TestSpanSerializerRoundTripClassAndStruct() {
#if NET8_0_OR_GREATER
    var expected = new SpanHeaderClass {
        Version = 3,
        Flags = 0x1234,
        Mode = 7,
        Scale = 2.5f,
        Tail = -42,
    };

    var writer = new ArrayBufferWriter<byte>();
    SchemaSerializer.Serialize(expected, writer, Endianness.LittleEndian);
    Assert.That(writer.WrittenCount, Is.EqualTo(SpanHeaderClass.SCHEMA_SIZE));

    var bytes = SchemaSerializer.ToArray(expected, Endianness.LittleEndian);
    CollectionAssert.AreEqual(writer.WrittenSpan.ToArray(), bytes);

    var stackBuf = new byte[SpanHeaderClass.SCHEMA_SIZE];
    Assert.That(
        SchemaSerializer.TrySerializeFast(
            expected,
            stackBuf,
            out var written,
            Endianness.LittleEndian),
        Is.True);
    Assert.That(written, Is.EqualTo(SpanHeaderClass.SCHEMA_SIZE));
    CollectionAssert.AreEqual(bytes, stackBuf);

    var actual = SchemaSerializer.Deserialize<SpanHeaderClass>(
        bytes,
        Endianness.LittleEndian);
    Assert.That(actual.Version, Is.EqualTo(expected.Version));
    Assert.That(actual.Flags, Is.EqualTo(expected.Flags));
    Assert.That(actual.Mode, Is.EqualTo(expected.Mode));
    Assert.That(actual.Scale, Is.EqualTo(expected.Scale));
    Assert.That(actual.Tail, Is.EqualTo(expected.Tail));

    Assert.That(
        SchemaSerializer.TryDeserializeFast<SpanHeaderClass>(
            bytes,
            out var fastActual,
            Endianness.LittleEndian),
        Is.True);
    Assert.That(fastActual.Tail, Is.EqualTo(expected.Tail));

    var beStruct = new PackedBigEndianStruct {
        Id = 0x01020304,
        Type = 0x0506,
        Reserved = 0x0708,
    };
    var beBytes = SchemaSerializer.ToArray(beStruct);
    CollectionAssert.AreEqual(
        new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 },
        beBytes);
    Assert.That(
        SchemaSerializer.TryDeserializeFast<PackedBigEndianStruct>(
            beBytes,
            out var decodedStruct),
        Is.True);
    Assert.That(decodedStruct, Is.EqualTo(beStruct));

    using var br = new SchemaBinaryReader(beBytes);
    var viaReader = br.ReadNew<PackedBigEndianStruct>();
    Assert.That(viaReader, Is.EqualTo(beStruct));
#else
    await Task.CompletedTask;
#endif
  }

  [Test]
  public async Task TestBulkStructArraysPackedAndPaddedRoundTrip() {
    var input = new BulkArrayContainer {
        BeItems = [
            new PackedBigEndianStruct { Id = 0x11223344, Type = 0x5566, Reserved = 0x7788 },
            new PackedBigEndianStruct { Id = 0xAABBCCDD, Type = 0x1234, Reserved = 0x5678 },
        ],
        PaddedItems = [
            new PaddedStruct { A = 0x01020304, B = 0x55 },
            new PaddedStruct { A = 0x10203040, B = 0x66 },
        ],
        Tags = [new FourCc("HEAD"), new FourCc("DATA")],
        Palette = [new Rgb565(0x1F, 0x20, 0x05), new Rgb565(0x01, 0x3F, 0x1F)],
        Matrices = [Matrix3x4.Identity],
        Colors = [new Rgba32(10, 20, 30, 255), new Rgba32(40, 50, 60, 128)],
        Vectors = [new Vector3i(1, -2, 3), new Vector3i(4, 5, -6)],
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(
        input,
        Endianness.LittleEndian);

    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    input.Write(bw);
    var rwBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(rwBytes, Endianness.LittleEndian);
    var decoded = br.ReadNew<BulkArrayContainer>();
    CollectionAssert.AreEqual(input.BeItems, decoded.BeItems);
    CollectionAssert.AreEqual(input.PaddedItems, decoded.PaddedItems);
    CollectionAssert.AreEqual(input.Tags, decoded.Tags);
    CollectionAssert.AreEqual(input.Palette, decoded.Palette);
    CollectionAssert.AreEqual(input.Matrices, decoded.Matrices);
    CollectionAssert.AreEqual(input.Colors, decoded.Colors);
    CollectionAssert.AreEqual(input.Vectors, decoded.Vectors);

#if NET8_0_OR_GREATER
    var serialized = SchemaSerializer.ToArray(input, Endianness.LittleEndian);
    var spanDecoded = SchemaSerializer.Deserialize<BulkArrayContainer>(
        serialized,
        Endianness.LittleEndian);
    CollectionAssert.AreEqual(input.BeItems, spanDecoded.BeItems);
    CollectionAssert.AreEqual(input.PaddedItems, spanDecoded.PaddedItems);
    CollectionAssert.AreEqual(input.Tags, spanDecoded.Tags);
    CollectionAssert.AreEqual(input.Palette, spanDecoded.Palette);
    CollectionAssert.AreEqual(input.Colors, spanDecoded.Colors);
    CollectionAssert.AreEqual(input.Vectors, spanDecoded.Vectors);
#endif
  }

  [Test]
  public async Task TestConstantFoldedPointersAndSizesRoundTrip() {
    var input = new ConstantFixupPointersPacket { Payload = 0xDEADBEEF };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        input,
        Endianness.LittleEndian);

    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    input.Write(bw);
    var rwBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(rwBytes, Endianness.LittleEndian);
    var decoded = br.ReadNew<ConstantFixupPointersPacket>();
    Assert.That(decoded.SelfRelPtr, Is.EqualTo(12u));
    Assert.That(decoded.BaseRelPtr, Is.EqualTo(12u));
    Assert.That(decoded.PayloadSize, Is.EqualTo(4u));
    Assert.That(decoded.Payload, Is.EqualTo(0xDEADBEEFu));
  }
}

