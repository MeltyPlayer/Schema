using System;
using System.Buffers;
using System.Runtime.InteropServices;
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

#if NET8_0_OR_GREATER
  [BinarySchema]
  public partial class MutableRefItem : IBinaryConvertible {
    public int A { get; set; }
    public float B { get; set; }
  }

  [BinarySchema]
  public partial class MutableCollectionContainer : IBinaryConvertible {
    [ElementCount(IntegerType.Int32)]
    public MutableRefItem[] ArrayItems { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public System.Collections.Generic.List<MutableRefItem> ListItems { get; set; } = [];
  }

  [BinarySchema]
  public partial class ReentrantToArraySchema : IBinarySerializable {
    public int OuterValue { get; set; }

    public void Write(IBinaryWriter bw) {
      var nested = SchemaSerializer.ToArray(new PackedBigEndianStruct {
          Id = 0x12345678,
          Type = 0x1122,
          Reserved = 0x3344,
      });
      bw.WriteInt32(this.OuterValue);
      bw.WriteBytes(nested);
    }
  }

  [Test]
  public void TestDeserializeIntoReusesGraphZeroAllocAndHandlesFallbacks() {
    var source = new MutableCollectionContainer {
        ArrayItems = [
            new MutableRefItem { A = 1, B = 1.5f },
            new MutableRefItem { A = 2, B = 2.5f },
        ],
        ListItems = [
            new MutableRefItem { A = 3, B = 3.5f },
            new MutableRefItem { A = 4, B = 4.5f },
        ],
    };
    var bytes = SchemaSerializer.ToArray(source, Endianness.LittleEndian);

    var target = new MutableCollectionContainer();
    SchemaSerializer.DeserializeInto(
        bytes.AsSpan(),
        target,
        Endianness.LittleEndian);

    var originalArray = target.ArrayItems;
    var originalArrayItem0 = target.ArrayItems[0];
    var originalList = target.ListItems;
    var originalListItem0 = target.ListItems[0];

    var before = System.GC.GetAllocatedBytesForCurrentThread();
    SchemaSerializer.DeserializeInto(
        bytes.AsSpan(),
        target,
        Endianness.LittleEndian);
    var after = System.GC.GetAllocatedBytesForCurrentThread();

    Assert.That(target.ArrayItems, Is.SameAs(originalArray));
    Assert.That(target.ArrayItems[0], Is.SameAs(originalArrayItem0));
    Assert.That(target.ListItems, Is.SameAs(originalList));
    Assert.That(target.ListItems[0], Is.SameAs(originalListItem0));
    Assert.That(target.ArrayItems[1].B, Is.EqualTo(2.5f));
    Assert.That(target.ListItems[1].A, Is.EqualTo(4));
    Assert.That(after - before, Is.EqualTo(0));

    SchemaSerializer.DeserializeInto(
        (System.ReadOnlyMemory<byte>) bytes.AsMemory(),
        target,
        Endianness.LittleEndian);
    Assert.That(target.ArrayItems, Is.SameAs(originalArray));

    Assert.Throws<System.ArgumentNullException>(
        () => SchemaSerializer.DeserializeInto<MutableCollectionContainer>(
            bytes.AsSpan(),
            null!));

    var fallbackPacket = new ConstantFixupPointersPacket { Payload = 0xCAFEBABE };
    var writer = new ArrayBufferWriter<byte>();
    SchemaSerializer.Serialize(fallbackPacket, writer, Endianness.LittleEndian);
    var fallbackBytes = SchemaSerializer.ToArray(
        fallbackPacket,
        Endianness.LittleEndian);
    CollectionAssert.AreEqual(writer.WrittenSpan.ToArray(), fallbackBytes);

    var fallbackTarget = new ConstantFixupPointersPacket();
    SchemaSerializer.DeserializeInto(
        fallbackBytes.AsSpan(),
        fallbackTarget,
        Endianness.LittleEndian);
    Assert.That(fallbackTarget.Payload, Is.EqualTo(0xCAFEBABEu));
    Assert.That(fallbackTarget.SelfRelPtr, Is.EqualTo(12u));
  }

  [Test]
  public void TestDeserializeStructAndReentrantToArray() {
    var beStruct = new PackedBigEndianStruct {
        Id = 0x01020304,
        Type = 0x0506,
        Reserved = 0x0708,
    };
    var beBytes = SchemaSerializer.ToArray(beStruct);
    var decodedSpan = SchemaSerializer.Deserialize<PackedBigEndianStruct>(
        beBytes.AsSpan());
    var decodedMem = SchemaSerializer.Deserialize<PackedBigEndianStruct>(
        (System.ReadOnlyMemory<byte>) beBytes.AsMemory());
    Assert.That(decodedSpan, Is.EqualTo(beStruct));
    Assert.That(decodedMem, Is.EqualTo(beStruct));

    var outer = SchemaSerializer.ToArray(new ReentrantToArraySchema { OuterValue = 99 });
    Assert.That(outer.Length, Is.EqualTo(12));
  }

  public enum Slice7ShortEnum : ushort {
    Alpha = 1,
    Beta = 0x1234,
    Gamma = 0xABCD,
  }

  public enum Slice7IntEnum : int {
    Zero = 0,
    One = 1,
    Two = 2,
  }

  [BitFieldSchema(IntegerType.UInt16)]
  [BigEndian]
  public partial struct Slice7BitFieldFlags : IBinaryConvertible {
    [Bits(1)]
    public partial bool Enabled { get; set; }

    [Bits(7)]
    public partial byte Channel { get; set; }

    [Bits(8)]
    public partial byte Priority { get; set; }
  }

  [BinarySchema]
  public abstract partial class Slice7AbstractAlignedBase : IBinaryConvertible {
    [RPosition]
    public long HeaderPos { get; protected set; }

    public byte Tag { get; set; }

    [AlignStart(4, FillByte = 0xCC)]
    [BigEndian]
    public uint BigEndianWord { get; set; }
  }

  [BinarySchema]
  [AlignEnd(4)]
  public partial class Slice7DerivedAlignedChild : Slice7AbstractAlignedBase {
    public Slice7BitFieldFlags Flags { get; set; }

    [ElementCount(IntegerType.Byte)]
    [IntegerFormat(IntegerType.Byte)]
    public bool[] Bools { get; set; } = [];

    [ElementCount(IntegerType.Byte)]
    [IntegerFormat(IntegerType.UInt16)]
    public System.Collections.Generic.List<Slice7ShortEnum> ShortEnums { get; } = [];

    [ElementCount(IntegerType.Byte)]
    [IntegerFormat(IntegerType.Byte)]
    public Slice7IntEnum[] CompactEnums { get; set; } = [];
  }

  [BinarySchema]
  public partial class Slice7ConcreteBase : IBinaryConvertible {
    public ushort BaseId { get; set; }
  }

  [BinarySchema]
  public partial class Slice7ConcreteDerived : Slice7ConcreteBase {
    public uint DerivedPayload { get; set; }
  }

  [BinarySchema]
  public readonly partial record struct Slice7ValueRecord(
      [property: RPosition] long Offset,
      [property: BigEndian] ushort Code,
      byte Marker) : IBinaryConvertible<Slice7ValueRecord>;

  [Test]
  public void TestSlice7SpanExpansionBitFieldInheritanceAndChunkReuse() {
    var input = new Slice7DerivedAlignedChild {
        Tag = 0x42,
        BigEndianWord = 0x11223344,
        Flags = new Slice7BitFieldFlags { Enabled = true, Channel = 99, Priority = 200 },
        Bools = [false, true, false, true, true],
        CompactEnums = [Slice7IntEnum.One, Slice7IntEnum.Two, Slice7IntEnum.Zero],
    };
    input.ShortEnums.Add(Slice7ShortEnum.Beta);
    input.ShortEnums.Add(Slice7ShortEnum.Gamma);

    var serialized = SchemaSerializer.ToArray(input, Endianness.LittleEndian);
    Assert.That(serialized.Length % 4, Is.EqualTo(0));
    Assert.That(serialized[1], Is.EqualTo(0xCC));

    var concrete = new Slice7ConcreteDerived { BaseId = 0x1234, DerivedPayload = 0x89ABCDEF };
    var concreteBytes = SchemaSerializer.ToArray(concrete, Endianness.LittleEndian);
    var concreteDecoded = SchemaSerializer.Deserialize<Slice7ConcreteDerived>(concreteBytes, Endianness.LittleEndian);
    Assert.That(concreteDecoded.BaseId, Is.EqualTo(concrete.BaseId));
    Assert.That(concreteDecoded.DerivedPayload, Is.EqualTo(concrete.DerivedPayload));

    var des = SchemaSerializer.Deserialize<Slice7DerivedAlignedChild>(
        serialized,
        Endianness.LittleEndian);
    Assert.That(des.HeaderPos, Is.EqualTo(0));
    Assert.That(des.Tag, Is.EqualTo(0x42));
    Assert.That(des.BigEndianWord, Is.EqualTo(0x11223344u));
    Assert.That(des.Flags, Is.EqualTo(input.Flags));
    CollectionAssert.AreEqual(input.Bools, des.Bools);
    CollectionAssert.AreEqual(input.ShortEnums, des.ShortEnums);
    CollectionAssert.AreEqual(input.CompactEnums, des.CompactEnums);

    // Non-zero base position inside SchemaBinaryReader + ReadNew + WriteValue
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteByte(0xEE);
    bw.WriteValue(input);
    var offsetPayload = bw.ToArray();

    using var br = new SchemaBinaryReader(offsetPayload, Endianness.LittleEndian);
    Assert.That(br.ReadByte(), Is.EqualTo(0xEE));
    var fromReader = br.ReadNew<Slice7DerivedAlignedChild>();
    Assert.That(fromReader.HeaderPos, Is.EqualTo(1));
    Assert.That(fromReader.BigEndianWord, Is.EqualTo(0x11223344u));
    Assert.That(fromReader.Flags, Is.EqualTo(input.Flags));
    CollectionAssert.AreEqual(input.Bools, fromReader.Bools);
    CollectionAssert.AreEqual(input.ShortEnums, fromReader.ShortEnums);
    CollectionAssert.AreEqual(input.CompactEnums, fromReader.CompactEnums);

    // Bool[] non-0/1 raw byte normalization
    var boolInput = new byte[] { 2, 1, 0, 255, 42 };
    var sr = new SchemaSpanReader(boolInput);
    Span<bool> decodedBools = stackalloc bool[5];
    Assert.That(sr.TryReadBools(decodedBools), Is.True);
    CollectionAssert.AreEqual(
        new[] { true, true, false, true, true },
        decodedBools.ToArray());

    // Value-type [BinarySchema] + [BitFieldSchema] ReadNew/ReadNews/ReadNewStatic/ReadNewsStatic
    var records = new[] {
        new Slice7ValueRecord(1, 0x1234, 7),
        new Slice7ValueRecord(4, 0xABCD, 9),
    };
    using var recBw = new SchemaBinaryWriter(Endianness.LittleEndian);
    recBw.WriteByte(0xAA);
    foreach (var r in records) {
      recBw.WriteValue(r);
    }
    var recBytes = recBw.ToArray();
    using var recBr = new SchemaBinaryReader(recBytes, Endianness.LittleEndian);
    Assert.That(recBr.ReadByte(), Is.EqualTo(0xAA));
    Span<Slice7ValueRecord> staticRecords = stackalloc Slice7ValueRecord[2];
    recBr.ReadNewsStatic(staticRecords);
    Assert.That(staticRecords[0], Is.EqualTo(records[0]));
    Assert.That(staticRecords[1], Is.EqualTo(records[1]));

    var bfArr = new[] { input.Flags, new Slice7BitFieldFlags { Enabled = false, Channel = 5, Priority = 1 } };
    using var bfBw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bfBw.WriteValue(bfArr[0]);
    bfBw.WriteValue(bfArr[1]);
    using var bfBr = new SchemaBinaryReader(bfBw.ToArray(), Endianness.LittleEndian);
    var bfOut = new Slice7BitFieldFlags[2];
    bfBr.ReadNews<Slice7BitFieldFlags>(bfOut);
    CollectionAssert.AreEqual(bfArr, bfOut);

    bfBr.Position = 0;
    var bfStaticOut = new Slice7BitFieldFlags[2];
    bfBr.ReadNewsStatic<Slice7BitFieldFlags>(bfStaticOut);
    CollectionAssert.AreEqual(bfArr, bfStaticOut);

    // Raw payload array buffer reuse & Magic ASCII optimization
    var chunk = new OuterMagicChunk {
        Inner = new InnerDataChunk { Data = [1, 2, 3, 4] },
    };
    using var chkBw = new SchemaBinaryWriter(Endianness.LittleEndian);
    chunk.Write(chkBw);
    var chkBytes = chkBw.ToArray();

    var targetUnknown = new InnerDataChunk { Data = new byte[4] };
    var origBuf = targetUnknown.Data;
    var targetChunk = new OuterMagicChunk { Inner = targetUnknown };
    using var chkBr = new SchemaBinaryReader(chkBytes, Endianness.LittleEndian);
    targetChunk.Read(chkBr);
    Assert.That(targetUnknown.Data, Is.SameAs(origBuf));
    CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, targetUnknown.Data);
  }

  [BinarySchema]
  [Magic("DATA")]
  public partial class InnerDataChunk : IBinaryConvertible {
    [WSequenceByteCountOf(nameof(Data))]
    public uint Size { get; private set; }

    [RSequenceByteCount(nameof(Size))]
    public byte[] Data { get; set; } = [];
  }

  [BinarySchema]
  [Magic("OUTR")]
  public partial class OuterMagicChunk : IBinaryConvertible {
    [WSizeOfMember(nameof(Inner))]
    public uint Size { get; set; }

    [RScopedSize(nameof(Size))]
    public InnerDataChunk Inner { get; set; } = new();
  }

  [BinarySchema]
  public partial class SpanOptionalChild : IBinaryConvertible {
    public uint Value { get; set; }
  }

  [BinarySchema]
  public partial class SpanFastPathAllPrimitivesAndKnownStructs : IBinaryConvertible {
    [PadStart(2, FillByte = 0xAA)]
    [PadEnd(1, FillByte = 0xBB)]
    public byte Tag { get; set; }

    [If(IntegerType.UInt16)]
    public SpanOptionalChild? OptionalChild { get; set; }

    public System.Numerics.Vector2 Vec2 { get; set; }
    public System.Numerics.Vector3 Vec3 { get; set; }
    public System.Numerics.Vector4 Vec4 { get; set; }
    public System.Numerics.Quaternion Quat { get; set; }
    public System.Numerics.Matrix3x2 Mat3x2 { get; set; }
    public System.Numerics.Matrix4x4 Mat4x4 { get; set; }
  }

  [BinarySchema]
  public partial class SpanEmptyFallbackPacket : IBinaryConvertible {
    [RUntilEof]
    public byte[] Tail { get; set; } = [];
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestSpanFastPathKnownStructsPadIfAndFailureBoundaries(
      Endianness endianness) {
    Assert.That(new SpanFastPathAllPrimitivesAndKnownStructs(), Is.InstanceOf<ISchemaSpanFastWritable>());
    Assert.That(new SpanFastPathAllPrimitivesAndKnownStructs(), Is.InstanceOf<ISchemaSpanFastMutableReadable>());

    foreach (var child in new[] { new SpanOptionalChild { Value = 0x12345678 }, null }) {
      var expected = new SpanFastPathAllPrimitivesAndKnownStructs {
          Tag = 0x5E,
          OptionalChild = child,
          Vec2 = new(1f, -2f),
          Vec3 = new(3f, 4f, -5f),
          Vec4 = new(1f, 2f, 3f, 4f),
          Quat = new(0.25f, -0.5f, 0.75f, 1f),
          Mat3x2 = new(1, 2, 3, 4, 5, 6),
          Mat4x4 = new(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16),
      };

      var spanBytes = SchemaSerializer.ToArray(expected, endianness);
      var abw = new ArrayBufferWriter<byte>();
      SchemaSerializer.Serialize(expected, abw, endianness);
      CollectionAssert.AreEqual(spanBytes, abw.WrittenSpan.ToArray());

      using var bw = new SchemaBinaryWriter(endianness);
      expected.Write(bw);
      var streamBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
      CollectionAssert.AreEqual(streamBytes, spanBytes);

      var spanDecoded = SchemaSerializer.Deserialize<SpanFastPathAllPrimitivesAndKnownStructs>(
          spanBytes.AsSpan(),
          endianness);
      Assert.That(spanDecoded.Tag, Is.EqualTo(expected.Tag));
      Assert.That(spanDecoded.OptionalChild?.Value, Is.EqualTo(expected.OptionalChild?.Value));
      Assert.That(spanDecoded.Vec2, Is.EqualTo(expected.Vec2));
      Assert.That(spanDecoded.Vec3, Is.EqualTo(expected.Vec3));
      Assert.That(spanDecoded.Vec4, Is.EqualTo(expected.Vec4));
      Assert.That(spanDecoded.Quat, Is.EqualTo(expected.Quat));
      Assert.That(spanDecoded.Mat3x2, Is.EqualTo(expected.Mat3x2));
      Assert.That(spanDecoded.Mat4x4, Is.EqualTo(expected.Mat4x4));

      Assert.That(
          SchemaSerializer.TryDeserializeFast<SpanFastPathAllPrimitivesAndKnownStructs>(
              spanBytes.AsSpan(0, spanBytes.Length - 1),
              out _,
              endianness),
          Is.False);

      var target = new SpanFastPathAllPrimitivesAndKnownStructs();
      SchemaSerializer.DeserializeInto((ReadOnlyMemory<byte>) spanBytes.AsMemory(), target, endianness);
      Assert.That(target.Mat3x2, Is.EqualTo(expected.Mat3x2));
      Assert.That(target.Quat, Is.EqualTo(expected.Quat));
    }

    // TrySerializeFast returns false on undersized buffer for static-size schemas
    var header = new SpanHeaderClass { Version = 1, Flags = 2, Mode = 3, Scale = 1f, Tail = 4 };
    var tooSmall = new byte[SpanHeaderClass.SCHEMA_SIZE - 1];
    Assert.That(
        SchemaSerializer.TrySerializeFast(header, tooSmall, out var written, endianness),
        Is.False);
    Assert.That(written, Is.EqualTo(0));

    // Empty span fallback path in SchemaSerializer.Deserialize / DeserializeInto
    var emptyDecoded = SchemaSerializer.Deserialize<SpanEmptyFallbackPacket>(
        ReadOnlySpan<byte>.Empty,
        endianness);
    Assert.That(emptyDecoded.Tail.Length, Is.EqualTo(0));

    var emptyTarget = new SpanEmptyFallbackPacket { Tail = [1, 2] };
    SchemaSerializer.DeserializeInto(ReadOnlySpan<byte>.Empty, emptyTarget, endianness);
    Assert.That(emptyTarget.Tail.Length, Is.EqualTo(0));
  }

  [BinarySchema]
  [StructLayout(LayoutKind.Sequential, Size = 16)]
  public partial struct ExplicitSizePaddedStruct : IBinaryConvertible {
    public int X { get; set; }
    public int Y { get; set; }
  }

  [BinarySchema]
  public partial struct MixedWidthItem : IBinaryConvertible {
    public uint A { get; set; }
    public byte B { get; set; }
  }

  [BinarySchema]
  public partial class MixedWidthAndExplicitSizeContainer : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    public Memory<MixedWidthItem> MemItems { get; set; }

    [ElementCount(IntegerType.Byte)]
    public ReadOnlyMemory<MixedWidthItem> RoMemItems { get; set; }

    [ElementCount(IntegerType.Byte)]
    public ExplicitSizePaddedStruct[] SizedItems { get; set; } = [];
  }

  [BinarySchema]
  public partial class InheritingChildPacket : IBinaryConvertible {
    public uint Val { get; set; }

    [ElementCount(IntegerType.UInt16)]
    public ushort[] Shorts { get; set; } = [];
  }

  [BinarySchema]
  [BigEndian]
  public partial class BigEndianParentWithChildPacket : IBinaryConvertible {
    public InheritingChildPacket Child { get; set; } = new();
    public byte Tail { get; set; }
  }

  [BinarySchema]
  public partial class OtherMemberByteLengthPacket : IBinaryConvertible {
    [WSequenceByteCountOf(nameof(Values))]
    public byte ByteLen { get; private set; }

    [RSequenceByteCount(nameof(ByteLen))]
    public uint[] Values { get; set; } = [];
  }

  [BinarySchema]
  public partial class MutableReadOnlyPosSpanPacket : IBinaryConvertible {
    public ushort Header { get; set; }

    [RPosition]
    public long ExpectedAfterHeaderPos { get; } = 2;

    public uint Payload { get; set; }
  }

  [BinarySchema]
  public partial class ChildByteCountSpanSeq : IBinaryConvertible {
    [WSequenceByteCountOf(nameof(Ints))]
    public byte ByteLen { get; private set; }

    [RSequenceByteCount(nameof(ByteLen))]
    public int[] Ints { get; set; } = [];
  }

  [BinarySchema]
  public partial class ParentWithByteCountChildSpan : IBinaryConvertible {
    public byte Prefix { get; set; }
    public ChildByteCountSpanSeq Child { get; } = new();
  }

  [BinarySchema]
  public partial class ImmediateCharCountChildSpan : IBinaryConvertible {
    [CharCount<ushort>]
    public string Text { get; set; } = "";
  }

  [BinarySchema]
  public partial class ParentWithImmediateCharCountChildSpan : IBinaryConvertible {
    [ElementCount<ushort>]
    public ImmediateCharCountChildSpan[] Entries { get; set; } = [];
  }

  [BinarySchema]
  public partial class ReadOnlyFixedArrayChildSpan : IBinaryConvertible {
    public byte Tag { get; set; }
    public byte[] Fixed { get; } = new byte[4];
  }

  [BinarySchema]
  public partial class ParentWithReadOnlyFixedArrayChildSpan : IBinaryConvertible {
    public ReadOnlyFixedArrayChildSpan Header { get; } = new();
    public uint Value { get; set; }
  }

  [BinarySchema]
  public partial struct NullableStructItemSpan : IBinaryConvertible {
    public byte R { get; set; }
    public byte G { get; set; }
  }

  [BitFieldSchema<ushort>]
  public partial struct NullableBitFieldSpan : IBinaryConvertible {
    [Bits(8)]
    public partial byte Low { get; set; }

    [Bits(8)]
    public partial byte High { get; set; }
  }

  [BinarySchema]
  public partial class ContainerWithNullableStructsSpan : IBinaryConvertible {
    [IntegerFormat<byte>]
    [WHasValue(nameof(StructItem))]
    public bool HasItems { get; private set; }

    [RIf(nameof(HasItems))]
    public NullableStructItemSpan? StructItem { get; set; }

    [RIf(nameof(HasItems))]
    public NullableBitFieldSpan? BitItem { get; set; }
  }

  [BinarySchema]
  public sealed partial class MutablePrimaryCtorPacket(uint runtimeKey) : IBinaryDeserializable {
    public uint Header { get; set; }
    public ushort Flags { get; set; }
    public uint GetKey() => runtimeKey;
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestMixedMemoryExplicitStructSizeParentEndiannessAndDivisibility(
      Endianness endianness) {
    var mixed = new MixedWidthAndExplicitSizeContainer {
        MemItems = new[] { new MixedWidthItem { A = 0x11223344, B = 0x55 } },
        RoMemItems = new[] { new MixedWidthItem { A = 0x66778899, B = 0xAA } },
        SizedItems = [new ExplicitSizePaddedStruct { X = 10, Y = 20 }],
    };
    // MixedWidthItem has Const size 5 (not padded 8), ExplicitSizePaddedStruct writes 8 bytes (not Size=16)
    await BinarySchemaAssert.WritesAndReadsIdentically(mixed, endianness);

    var parentBe = new BigEndianParentWithChildPacket {
        Child = new InheritingChildPacket {
            Val = 0x12345678,
            Shorts = [0xABCD, 0x1234],
        },
        Tail = 0x77,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(parentBe, Endianness.LittleEndian);

    // Explicitly verify child values + big-endian wire bytes via SchemaSerializer when caller passes LittleEndian
    var beBytes = SchemaSerializer.ToArray(parentBe, Endianness.LittleEndian);
    CollectionAssert.AreEqual(
        new byte[] {
            0x12, 0x34, 0x56, 0x78,
            0x00, 0x02,
            0xAB, 0xCD, 0x12, 0x34,
            0x77,
        },
        beBytes);
    var decodedParent = SchemaSerializer.Deserialize<BigEndianParentWithChildPacket>(
        beBytes,
        Endianness.LittleEndian);
    Assert.That(decodedParent.Child.Val, Is.EqualTo(0x12345678u));
    CollectionAssert.AreEqual(new ushort[] { 0xABCD, 0x1234 }, decodedParent.Child.Shorts);

    // Non-divisible OtherMember byte length fails cleanly in TryDeserializeFast
    byte[] badDivisible = [5, 1, 2, 3, 4, 5];
    Assert.That(
        SchemaSerializer.TryDeserializeFast<OtherMemberByteLengthPacket>(badDivisible, out _),
        Is.False);

    // Variable-size TrySerializeFast returns false on undersized destination instead of throwing
    var varSized = new MixedWidthAndExplicitSizeContainer {
        MemItems = new[] { new MixedWidthItem { A = 1, B = 2 } },
        RoMemItems = new[] { new MixedWidthItem { A = 3, B = 4 } },
        SizedItems = [new ExplicitSizePaddedStruct { X = 5, Y = 6 }],
    };
    Assert.That(varSized.FastStaticByteSize, Is.Null);
    var tinyDest = new byte[4];
    Assert.That(
        SchemaSerializer.TrySerializeFast(varSized, tinyDest, out var varWritten, endianness),
        Is.False);
    Assert.That(varWritten, Is.EqualTo(0));

    var exactBuf = SchemaSerializer.ToArray(varSized, endianness);
    var fitDest = new byte[exactBuf.Length];
    Assert.That(
        SchemaSerializer.TrySerializeFast(varSized, fitDest, out var fitWritten, endianness),
        Is.True);
    Assert.That(fitWritten, Is.EqualTo(exactBuf.Length));
    CollectionAssert.AreEqual(exactBuf, fitDest);

    // Mutable class with read-only [RPosition] compiles cleanly and validates position in TryReadFast
    var roPosObj = new MutableReadOnlyPosSpanPacket { Header = 0x1234, Payload = 0x89ABCDEFu };
    var roPosBytes = SchemaSerializer.ToArray(roPosObj, Endianness.LittleEndian);
    Assert.That(
        SchemaSerializer.TryDeserializeFast<MutableReadOnlyPosSpanPacket>(
            roPosBytes,
            out var decodedRoPos,
            Endianness.LittleEndian),
        Is.True);
    Assert.That(decodedRoPos.Header, Is.EqualTo(0x1234));
    Assert.That(decodedRoPos.Payload, Is.EqualTo(0x89ABCDEFu));

    // Nested child with [RSequenceByteCount(nameof(ByteLen))] keeps parent Span fast-path eligible
    var parentByteCount = new ParentWithByteCountChildSpan {
        Prefix = 0x7A,
        Child = { Ints = [10, 20, 30] },
    };
    var parentBytes = SchemaSerializer.ToArray(parentByteCount, Endianness.LittleEndian);
    Assert.That(
        SchemaSerializer.TryDeserializeFast<ParentWithByteCountChildSpan>(
            parentBytes,
            out var decodedParentByteCount,
            Endianness.LittleEndian),
        Is.True);
    Assert.That(decodedParentByteCount.Prefix, Is.EqualTo(0x7A));
    CollectionAssert.AreEqual(new[] { 10, 20, 30 }, decodedParentByteCount.Child.Ints);

    // Nested child with generic [CharCount<ushort>] compiles and round-trips cleanly without Span mismatch
    var immediateCharCountObj = new ParentWithImmediateCharCountChildSpan {
        Entries = [new ImmediateCharCountChildSpan { Text = "hello" }],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        immediateCharCountObj,
        Endianness.LittleEndian);

    // Child with read-only fixed-size array ({ get; } = new byte[4]) compiles & round-trips cleanly
    var readOnlyArrParent = new ParentWithReadOnlyFixedArrayChildSpan {
        Header = { Tag = 0x42, Fixed = { [0] = 1, [1] = 2, [2] = 3, [3] = 4 } },
        Value = 0x11223344u,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        readOnlyArrParent,
        Endianness.LittleEndian);

    // Nullable struct & Nullable BitField under [RIf] compile & write cleanly via Span fast path
    var nullableStructsObj = new ContainerWithNullableStructsSpan {
        StructItem = new NullableStructItemSpan { R = 0xAA, G = 0xBB },
        BitItem = new NullableBitFieldSpan { Low = 0x12, High = 0x34 },
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(
        nullableStructsObj,
        Endianness.LittleEndian);

    // Mutable class with primary ctor params not matching serializable fields compiles cleanly
    var primaryCtorPacket = new MutablePrimaryCtorPacket(99u);
    using var ctorBr = new SchemaBinaryReader(new byte[] { 1, 0, 0, 0, 2, 0 }, Endianness.LittleEndian);
    primaryCtorPacket.Read(ctorBr);
    Assert.That(primaryCtorPacket.Header, Is.EqualTo(1u));
    Assert.That(primaryCtorPacket.Flags, Is.EqualTo((ushort) 2));
    Assert.That(primaryCtorPacket.GetKey(), Is.EqualTo(99u));

    // Slice 4: [NullIf] on static Span fast path
    var nullIfObj = new NullIfStaticSpanPacket {
        Threshold = null,
        NaNVal = null,
        TriBool = false,
        NarrowInt = 42,
    };
    Assert.That(
        ((ISchemaSpanFastWritable) nullIfObj).FastStaticByteSize,
        Is.EqualTo(NullIfStaticSpanPacket.SCHEMA_SIZE));
    var spanBytes = SchemaSerializer.ToArray(nullIfObj, Endianness.LittleEndian);
    Assert.That(spanBytes.Length, Is.EqualTo(NullIfStaticSpanPacket.SCHEMA_SIZE));
    Assert.That(
        SchemaSerializer.TryDeserializeFast<NullIfStaticSpanPacket>(
            spanBytes,
            out var decodedNullIf,
            Endianness.LittleEndian),
        Is.True);
    Assert.IsNull(decodedNullIf.Threshold);
    Assert.IsNull(decodedNullIf.NaNVal);
    Assert.IsFalse(decodedNullIf.TriBool!.Value);
    Assert.That(decodedNullIf.NarrowInt, Is.EqualTo((sbyte) 42));

    // Slice 4: [WHasValueFlag] + [WIsNullFlag] + [RIfFlag] + [RIfNotFlag] on Span fast path
    var flagObj = new FlagsSpanPacket {
        ItemA = 0x1122,
        ItemB = null,
    }.SetFlags(SpanSlice4Flags.PreserveBit | SpanSlice4Flags.OmitB);
    var flagBytes = SchemaSerializer.ToArray(flagObj, Endianness.LittleEndian);
    Assert.That(
        SchemaSerializer.TryDeserializeFast<FlagsSpanPacket>(
            flagBytes,
            out var decodedFlags,
            Endianness.LittleEndian),
        Is.True);
    Assert.That(decodedFlags.Flags, Is.EqualTo(SpanSlice4Flags.PreserveBit | SpanSlice4Flags.HasA | SpanSlice4Flags.OmitB));
    Assert.That(decodedFlags.ItemA, Is.EqualTo(0x1122));
    Assert.IsNull(decodedFlags.ItemB);

    // Slice 4: [RIfRemainingBytesAtLeast] + [RIfNotFlag] + [WIsNull] via SchemaSerializer fast path
    var tailPresent = new SpanRemainingBytesPacket { Prefix = 0x55, Tail = 0x12345678u };
    var tailBytes = SchemaSerializer.ToArray(tailPresent, Endianness.LittleEndian);
    Assert.That(tailBytes.Length, Is.EqualTo(5));
    Assert.That(
        SchemaSerializer.TryDeserializeFast<SpanRemainingBytesPacket>(
            tailBytes,
            out var decodedTailPresent,
            Endianness.LittleEndian),
        Is.True);
    Assert.That(decodedTailPresent.Tail, Is.EqualTo(0x12345678u));

    Assert.That(
        SchemaSerializer.TryDeserializeFast<SpanRemainingBytesPacket>(
            new byte[] { 0x55, 0x01, 0x02 }, // 2 remaining bytes < 4 -> skipped
            out var decodedTailShort,
            Endianness.LittleEndian),
        Is.True);
    Assert.That(decodedTailShort.Prefix, Is.EqualTo(0x55));
    Assert.IsNull(decodedTailShort.Tail);
  }
#endif

  [Flags]
  public enum SpanSlice4Flags : byte {
    None = 0,
    HasA = 1 << 0,
    OmitB = 1 << 1,
    PreserveBit = 1 << 6,
  }

  [BinarySchema]
  public partial class NullIfStaticSpanPacket : IBinaryConvertible {
    [NullIf(IfCompare.Less, 0f, Sentinel = -1f)]
    public float? Threshold { get; set; }

    [NullIf(float.NaN)]
    public float? NaNVal { get; set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? TriBool { get; set; }

    [NullIf((sbyte) -1)]
    public sbyte? NarrowInt { get; set; }
  }

  [BinarySchema]
  public partial class FlagsSpanPacket : IBinaryConvertible {
    [WHasValueFlag(SpanSlice4Flags.HasA, nameof(ItemA))]
    [WIsNullFlag(SpanSlice4Flags.OmitB, nameof(ItemB))]
    public SpanSlice4Flags Flags { get; private set; }

    public FlagsSpanPacket SetFlags(SpanSlice4Flags flags) {
      this.Flags = flags;
      return this;
    }

    [RIfFlag(nameof(Flags), SpanSlice4Flags.HasA)]
    public int? ItemA { get; set; }

    [RIfNotFlag(nameof(Flags), SpanSlice4Flags.OmitB)]
    public int? ItemB { get; set; }
  }

  [BinarySchema]
  public partial class SpanRemainingBytesPacket : IBinaryConvertible {
    public byte Prefix { get; set; }

    [RIfRemainingBytesAtLeast(4)]
    public uint? Tail { get; set; }
  }

  [BinarySchema]
  public partial class SpanNullableChildContainer : IBinaryConvertible {
    public byte Tag { get; set; }
    public SpanOptionalChild? Child { get; set; }
  }

  [Test]
  public void TestSpanWriteFastHandlesUnguardedNullableChildWhenNull() {
    var withNull = new SpanNullableChildContainer { Tag = 0x11, Child = null };
    Assert.That(withNull, Is.InstanceOf<ISchemaSpanFastWritable>());
    var bytes = SchemaSerializer.ToArray(withNull);
    CollectionAssert.AreEqual(new byte[] { 0x11 }, bytes);
  }
}

