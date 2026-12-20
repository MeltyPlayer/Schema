using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;
using schema.testing;
using schema.util.asserts;


namespace schema.binary;

public partial class KnownStructTests {
  [BinarySchema]
  private partial class Vector2Wrapper : IBinaryConvertible {
    public Vector2 Value { get; private set; }
  }

  [Test]
  public void TestReadingVector2() {
    using var br = SchemaMemoryStream.From([123f, 456f]).GetBinaryReader();
    Assert.AreEqual(new Vector2(123, 456), br.ReadNew<Vector2Wrapper>().Value);
  }

  [Test]
  public void TestWritingVector2() {
    var bw = new SchemaBinaryWriter();
    bw.WriteVector2(new Vector2(123, 456));

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;
    Assert.AreEqual(2 * 4, ms.Length);

    var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(123f, br.ReadSingle());
    Assert.AreEqual(456f, br.ReadSingle());
  }


  [BinarySchema]
  private partial class Vector2ListWrapper : IBinaryConvertible {
    [ElementCount(2)]
    public List<Vector2> Values { get; } = [];
  }

  [Test]
  public void TestReadingVector2List() {
    using var br = SchemaMemoryStream.From([123f, 234f, 345f, 456f])
                                     .GetBinaryReader();
    Asserts.Equal([new Vector2(123, 234), new Vector2(345, 456)],
                  br.ReadNew<Vector2ListWrapper>().Values);
  }

  [Test]
  public void TestWritingVector2List() {
    var bw = new SchemaBinaryWriter();
    bw.WriteVector2s([new Vector2(123, 234), new Vector2(345, 456)]);

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;
    Assert.AreEqual(4 * 4, ms.Length);

    var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(123f, br.ReadSingle());
    Assert.AreEqual(234f, br.ReadSingle());
    Assert.AreEqual(345f, br.ReadSingle());
    Assert.AreEqual(456f, br.ReadSingle());
  }

  [BinarySchema]
  private partial class Vector4Wrapper : IBinaryConvertible {
    public Vector4 Value { get; private set; }
  }

  [Test]
  public void TestReadingVector4() {
    using var br = SchemaMemoryStream.From([12f, 23f, 34f, 45f])
                                     .GetBinaryReader();
    Assert.AreEqual(new Vector4(12, 23, 34, 45),
                    br.ReadNew<Vector4Wrapper>().Value);
  }

  [Test]
  public void TestWritingVector4() {
    var bw = new SchemaBinaryWriter();
    bw.WriteVector4(new Vector4(12, 23, 34, 45));

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;
    Assert.AreEqual(4 * 4, ms.Length);

    var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(12f, br.ReadSingle());
    Assert.AreEqual(23f, br.ReadSingle());
    Assert.AreEqual(34f, br.ReadSingle());
    Assert.AreEqual(45f, br.ReadSingle());
  }


  [BinarySchema]
  private partial class QuaternionWrapper : IBinaryConvertible {
    public Quaternion Value { get; private set; }
  }

  [Test]
  public void TestReadingQuaternion() {
    using var br = SchemaMemoryStream.From([12f, 23f, 34f, 45f])
                                     .GetBinaryReader();
    Assert.AreEqual(new Quaternion(12, 23, 34, 45),
                    br.ReadNew<QuaternionWrapper>().Value);
  }

  [Test]
  public void TestWritingQuaternion() {
    var bw = new SchemaBinaryWriter();
    bw.WriteQuaternion(new Quaternion(12, 23, 34, 45));

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;
    Assert.AreEqual(4 * 4, ms.Length);

    var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(12f, br.ReadSingle());
    Assert.AreEqual(23f, br.ReadSingle());
    Assert.AreEqual(34f, br.ReadSingle());
    Assert.AreEqual(45f, br.ReadSingle());
  }


  [BinarySchema]
  private partial class GuidLittleEndianWrapper : IBinaryConvertible {
    public Guid Value { get; set; }
    [ElementCount(2)]
    public Guid[] Array { get; set; } = [];
  }

  [BinarySchema]
  [BigEndian]
  private partial class GuidBigEndianWrapper : IBinaryConvertible {
    public Guid Value { get; set; }
  }

  [BinarySchema]
  private partial class ReadOnlyKnownStructArrayWrapper : IBinaryConvertible {
    public Vector2[] Vectors { get; } = [new Vector2(1, 2), new Vector2(3, 4)];
    public Guid[] Guids { get; } = [new Guid("01020304-0506-0708-090a-0b0c0d0e0f10")];
  }

  [Test]
  public async Task TestGuidLittleEndianAndArrayRoundTrip() {
    var src = new GuidLittleEndianWrapper {
        Value = new Guid("01020304-0506-0708-090a-0b0c0d0e0f10"),
        Array = [
            new Guid("11223344-5566-7788-99aa-bbccddeeff00"),
            new Guid("abcdef01-2345-6789-abcd-ef0123456789"),
        ],
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteGuid(src.Value);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    CollectionAssert.AreEqual(src.Value.ToByteArray(), ms.ToArray());
  }

  [Test]
  public async Task TestGuidBigEndianUsesRfc4122ByteOrder() {
    var guid = new Guid("01020304-0506-0708-090a-0b0c0d0e0f10");
    var src = new GuidBigEndianWrapper { Value = guid };

    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(
        new byte[] {
            0x01, 0x02, 0x03, 0x04,
            0x05, 0x06,
            0x07, 0x08,
            0x09, 0x0a, 0x0b, 0x0c, 0x0d, 0x0e, 0x0f, 0x10,
        },
        bytes);
  }

  [Test]
  public async Task TestReadOnlyKnownStructArrayAssertion() {
    var src = new ReadOnlyKnownStructArrayWrapper();
    await BinarySchemaAssert.WritesAndReadsIdentically(src);
  }


  [BinarySchema]
  [BigEndian]
  private partial class FormattedKnownStructPacket : IBinaryConvertible {
    [NumberFormat(NumberType.Half)]
    public Vector3 HalfPos { get; set; }

    [NumberFormat(NumberType.UNorm8)]
    public Vector4 ByteColor { get; set; }

    [NumberFormat(NumberType.SNorm16)]
    public Quaternion Rot { get; set; }

    [NumberFormat<double>]
    public Vector2 DoubleUv { get; set; }

    [NumberFormat<Half>]
    [ElementCount(2)]
    public List<Vector2> HalfUvs { get; } = [];

    [NumberFormat(NumberType.UNorm8)]
    public Vector2[] FixedColors { get; } = [new Vector2(0f, 1f)];
  }

  [Test]
  public async Task TestFormattedVectorAndQuaternionRoundTrip() {
    var src = new FormattedKnownStructPacket {
        HalfPos = new Vector3(1.5f, -2.25f, 4.0f),
        ByteColor = new Vector4(0f, 1f, 0f, 1f),
        Rot = new Quaternion(-1f, 0f, 1f, 0f),
        DoubleUv = new Vector2(12.5f, -3.75f),
    };
    src.HalfUvs.Add(new Vector2(0.5f, -0.5f));
    src.HalfUvs.Add(new Vector2(2f, 4f));

    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // HalfPos (6B) + ByteColor (4B) + Rot (8B) + DoubleUv (16B) + HalfUvs (2*4B) + FixedColors (2B) = 44B
    Assert.AreEqual(44, bytes.Length);
  }

  [BinarySchema]
  [BigEndian]
  private partial class BulkFormattedAndColumnMajorPacket : IBinaryConvertible {
    [ElementCount(2)]
    [ColumnMajor]
    public Matrix4x4[] Matrices4x4 { get; set; } = [];

    [ElementCount(2)]
    [ColumnMajor]
    public Matrix3x2[] Matrices3x2 { get; set; } = [];

    [ElementCount(3)]
    [NumberFormat(NumberType.Half)]
    public Vector3[] Vectors { get; set; } = [];

    [ElementCount(3)]
    [NumberFormat(NumberType.Half)]
    public float[] Halves { get; set; } = [];

    [ElementCount(2)]
    [NumberFormat(NumberType.Single)]
    public double[] DoublesAsSingles { get; set; } = [];

    [ElementCount(3)]
    [IntegerFormat(IntegerType.UInt16)]
    public int[] UShortBackedInts { get; set; } = [];
  }

  [Test]
  public async Task TestBulkFormattedAndColumnMajorSchemaRoundTrip() {
    var src = new BulkFormattedAndColumnMajorPacket {
        Matrices4x4 = [
            new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16),
            Matrix4x4.Identity,
        ],
        Matrices3x2 = [
            new Matrix3x2(1, 2, 3, 4, 5, 6),
            Matrix3x2.Identity,
        ],
        Vectors = [
            new Vector3(1, 2, 3),
            new Vector3(-1, 0, 4),
            new Vector3(0.5f, -0.5f, 2f),
        ],
        Halves = [1.5f, -2.5f, 4f],
        DoublesAsSingles = [1.25, -3.5],
        UShortBackedInts = [10, 500, 65000],
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(src);
  }

  [BinarySchema]
  private partial class AllKnownFloatAndGuidPacket : IBinaryConvertible {
    public Vector2 V2 { get; set; }
    public Vector3 V3 { get; set; }
    public Vector4 V4 { get; set; }
    public Quaternion Quat { get; set; }
    public Matrix3x2 Mat3x2 { get; set; }
    public Matrix4x4 Mat4x4 { get; set; }
    public Guid Id { get; set; }
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestAllKnownStructsRowMajorBothEndiannessesRoundTrip(
      Endianness endianness) {
    var src = new AllKnownFloatAndGuidPacket {
        V2 = new Vector2(1.25f, -2.5f),
        V3 = new Vector3(3.5f, -4.25f, 5.125f),
        V4 = new Vector4(1f, 2f, -3f, 4.5f),
        Quat = new Quaternion(0.25f, -0.5f, 0.75f, 1f),
        Mat3x2 = new Matrix3x2(1, 2, 3, 4, 5, 6),
        Mat4x4 = new Matrix4x4(
            1, 2, 3, 4,
            5, 6, 7, 8,
            9, 10, 11, 12,
            13, 14, 15, 16),
        Id = new Guid("01020304-0506-0708-090a-0b0c0d0e0f10"),
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(src, endianness);
  }
}