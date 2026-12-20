using System;
using System.Numerics;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   Packed 32-bit RGBA1010102 color (<c>R:10, G:10, B:10, A:2</c> LSB-first).
/// </summary>
[BitFieldSchema(typeof(uint), BitOrder.LsbFirst)]
public partial struct Rgba1010102
    : IBinaryConvertible,
      IEquatable<Rgba1010102> {
  [Bits(10)]
  public partial ushort R { get; set; }

  [Bits(10)]
  public partial ushort G { get; set; }

  [Bits(10)]
  public partial ushort B { get; set; }

  [Bits(2)]
  public partial byte A { get; set; }

  public Rgba1010102(ushort r, ushort g, ushort b, byte a = 3)
    => this.RawValue =
        (r & 0x3FFu) |
        ((uint) (g & 0x3FF) << 10) |
        ((uint) (b & 0x3FF) << 20) |
        ((uint) (a & 0x3) << 30);

  public static Rgba1010102 FromNormalized(float r, float g, float b, float a = 1f)
    => new(
        ColorConversionHelper.NormalizedToUInt10(r),
        ColorConversionHelper.NormalizedToUInt10(g),
        ColorConversionHelper.NormalizedToUInt10(b),
        ColorConversionHelper.NormalizedToUInt2(a));

  public Rgba32 ToRgba32()
    => new(
        (byte) (this.R >> 2),
        (byte) (this.G >> 2),
        (byte) (this.B >> 2),
        (byte) (this.A * 85));

  public Vector4 ToVector4()
    => new(this.R / 1023f, this.G / 1023f, this.B / 1023f, this.A / 3f);

  public bool Equals(Rgba1010102 other) => this.RawValue == other.RawValue;
  public override bool Equals(object? obj)
    => obj is Rgba1010102 other && this.Equals(other);
  public override int GetHashCode() => this.RawValue.GetHashCode();

  public static bool operator ==(Rgba1010102 left, Rgba1010102 right) => left.Equals(right);
  public static bool operator !=(Rgba1010102 left, Rgba1010102 right) => !left.Equals(right);
}

