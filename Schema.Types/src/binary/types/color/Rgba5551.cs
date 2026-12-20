using System;
using System.Numerics;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   16-bit packed RGBA5551 color (<c>0xRRRRRGGGGGBBBBBA</c>, A in bit 0, B in [1..5], G in [6..10], R in [11..15]).
/// </summary>
[BitFieldSchema(typeof(ushort), BitOrder.LsbFirst)]
public partial struct Rgba5551 : IBinaryConvertible, IEquatable<Rgba5551> {
  [Bits(1)]
  public partial byte A { get; set; }

  [Bits(5)]
  public partial byte B { get; set; }

  [Bits(5)]
  public partial byte G { get; set; }

  [Bits(5)]
  public partial byte R { get; set; }

  public Rgba5551(byte r5, byte g5, byte b5, byte a1 = 1)
    => this.RawValue =
        (ushort) ((a1 & 0x1) |
                  ((b5 & 0x1F) << 1) |
                  ((g5 & 0x1F) << 6) |
                  ((r5 & 0x1F) << 11));

  public static Rgba5551 FromRgba32(Rgba32 rgba)
    => new(
        (byte) (rgba.R >> 3),
        (byte) (rgba.G >> 3),
        (byte) (rgba.B >> 3),
        (byte) (rgba.A >= 128 ? 1 : 0));

  public Rgba32 ToRgba32()
    => new(
        ColorConversionHelper.Expand5To8(this.R),
        ColorConversionHelper.Expand5To8(this.G),
        ColorConversionHelper.Expand5To8(this.B),
        this.A != 0 ? (byte) 255 : (byte) 0);

  public Vector4 ToVector4()
    => new(this.R / 31f, this.G / 31f, this.B / 31f, this.A != 0 ? 1f : 0f);

  public bool Equals(Rgba5551 other) => this.RawValue == other.RawValue;
  public override bool Equals(object? obj)
    => obj is Rgba5551 other && this.Equals(other);
  public override int GetHashCode() => this.RawValue.GetHashCode();

  public static bool operator ==(Rgba5551 left, Rgba5551 right) => left.Equals(right);
  public static bool operator !=(Rgba5551 left, Rgba5551 right) => !left.Equals(right);
}
