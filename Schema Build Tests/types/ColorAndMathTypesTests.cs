using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types.color;
using schema.binary.types.math;


namespace build.types;

internal partial class ColorAndMathTypesTests {
  [BinarySchema]
  private partial class ColorPacket : IBinaryConvertible {
    public Rgb24 Rgb { get; set; }
    public Rgba32 Rgba { get; set; }
    public Bgra32 Bgra { get; set; }
    public Argb32 Argb { get; set; }
    public Rgb565 Packed565 { get; set; }
    public Rgba5551 Packed5551 { get; set; }
    public Rgba4444 Packed4444 { get; set; }
    public Rgba1010102 Packed1010102 { get; set; }

    [BigEndian]
    public Rgb565 Packed565Be { get; set; }

    [ElementCount(2)]
    public Rgb24[] RgbPalette { get; set; } = [];
  }

  [BinarySchema]
  private partial class CompactMathPacket : IBinaryConvertible {
    public Vector2i V2i { get; set; }
    public Vector3i V3i { get; set; }
    public Vector4i V4i { get; set; }

    public Vector2s V2s { get; set; }
    public Vector3s V3s { get; set; }
    public Vector4s V4s { get; set; }

    public Vector2us V2us { get; set; }
    public Vector3us V3us { get; set; }
    public Vector4us V4us { get; set; }

    public Vector2b V2b { get; set; }
    public Vector3b V3b { get; set; }
    public Vector4b V4b { get; set; }

    public Vector2d V2d { get; set; }
    public Vector3d V3d { get; set; }
    public Vector4d V4d { get; set; }

    public Matrix3x3 M3x3 { get; set; }
    public Matrix3x4 M3x4 { get; set; }
    public Matrix4x3 M4x3 { get; set; }

    [BigEndian]
    public Vector3s V3sBe { get; set; }

    [ElementCount(2)]
    public Vector3i[] IntArray { get; set; } = [];
  }

  [Test]
  public async Task TestColorTypesRoundTripAndConversions() {
    var src = new ColorPacket {
        Rgb = new Rgb24(10, 20, 30),
        Rgba = new Rgba32(1, 2, 3, 4),
        Bgra = new Bgra32(100, 150, 200, 250),
        Argb = new Argb32(11, 22, 33, 44),
        Packed565 = new Rgb565(31, 63, 0),
        Packed5551 = new Rgba5551(31, 0, 16, 1),
        Packed4444 = new Rgba4444(15, 8, 4, 15),
        Packed1010102 = new Rgba1010102(1023, 512, 256, 3),
        Packed565Be = new Rgb565(31, 0, 0),
        RgbPalette = [new Rgb24(1, 2, 3), new Rgb24(4, 5, 6)],
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    Assert.AreEqual(new Rgba32(255, 255, 0, 255), src.Packed565.ToRgba32());
    Assert.AreEqual((ushort) 0xFFE0, src.Packed565.RawValue);
    Assert.AreEqual(new Rgba32(255, 255, 255, 255), Rgba4444.FromRgba32(255, 255, 255, 255).ToRgba32());
    Assert.AreEqual(new Rgba32(100, 150, 200, 250), src.Bgra.ToRgba32());
    Assert.AreEqual(new Rgba32(11, 22, 33, 44), src.Argb.ToRgba32());
    Assert.AreEqual((byte) 255, src.Packed1010102.ToRgba32().A);

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 3 + 4 + 4 + 4 + 2 + 2 + 2 + 4 + 2 + (2 * 3) = 33
    Assert.AreEqual(33, bytes.Length);
  }

  [Test]
  public async Task TestCompactMathTypesRoundTripAndEndianFallback() {
    var src = new CompactMathPacket {
        V2i = new Vector2i(-10, 20),
        V3i = new Vector3i(1, -2, 3),
        V4i = new Vector4i(10, 20, -30, 40),
        V2s = new Vector2s(-100, 200),
        V3s = new Vector3s(1, -2, 3),
        V4s = new Vector4s(-4, 5, -6, 7),
        V2us = new Vector2us(1000, 2000),
        V3us = new Vector3us(1, 2, 3),
        V4us = new Vector4us(10, 20, 30, 65535),
        V2b = new Vector2b(-128, 127),
        V3b = new Vector3b(-1, 0, 127),
        V4b = new Vector4b(-120, -5, 5, 120),
        V2d = new Vector2d(1.25, -2.5),
        V3d = new Vector3d(3.5, -4.5, 5.5),
        V4d = new Vector4d(1.0, 2.0, 3.0, 4.0),
        M3x3 = Matrix3x3.Identity,
        M3x4 = Matrix3x4.Identity,
        M4x3 = Matrix4x3.Identity,
        V3sBe = new Vector3s(0x0102, 0x0304, -1),
        IntArray = [new Vector3i(1, 2, 3), new Vector3i(-4, -5, -6)],
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    Assert.AreEqual((sbyte) -128, src.V2b.X);
    Assert.AreEqual(src.M3x4, src.M3x4.TransposeTo4x3().TransposeTo3x4());
    Assert.AreEqual(Matrix3x3.Identity, Matrix3x3.Identity.Transpose());

    // Blittable SCHEMA_SIZE checks on packed structs
    Assert.AreEqual(3, Vector3b.SCHEMA_SIZE);
    Assert.AreEqual(6, Vector3s.SCHEMA_SIZE);
    Assert.AreEqual(12, Vector3i.SCHEMA_SIZE);
    Assert.AreEqual(24, Vector3d.SCHEMA_SIZE);
    Assert.AreEqual(36, Matrix3x3.SCHEMA_SIZE);
    Assert.AreEqual(48, Matrix3x4.SCHEMA_SIZE);
    Assert.AreEqual(48, Matrix4x3.SCHEMA_SIZE);
  }
}

