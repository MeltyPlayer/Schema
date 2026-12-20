using System;
using System.Numerics;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   Packed 16-bit RGB565 color (<c>0xRRRRRGGGGGGBBBBB</c>).
/// </summary>
[BitFieldSchema(typeof(ushort), BitOrder.LsbFirst)]
public partial struct Rgb565
    : IBinaryConvertible,
      IEquatable<Rgb565> {
  [Bits(5)]
  public partial byte B { get; set; }

  [Bits(6)]
  public partial byte G { get; set; }

  [Bits(5)]
  public partial byte R { get; set; }

  public Rgb565(byte r, byte g, byte b)
    => this.RawValue =
        (ushort) ((b & 0x1F) | ((g & 0x3F) << 5) | ((r & 0x1F) << 11));

  public static Rgb565 FromRgba32(byte r, byte g, byte b)
    => new((byte) (r >> 3), (byte) (g >> 2), (byte) (b >> 3));

  public Rgba32 ToRgba32(byte a = 255)
    => new(
        ColorConversionHelper.Expand5To8(this.R),
        ColorConversionHelper.Expand6To8(this.G),
        ColorConversionHelper.Expand5To8(this.B),
        a);

  public Vector3 ToVector3()
    => new(this.R / 31f, this.G / 63f, this.B / 31f);

  public bool Equals(Rgb565 other) => this.RawValue == other.RawValue;
  public override bool Equals(object? obj)
    => obj is Rgb565 other && this.Equals(other);
  public override int GetHashCode() => this.RawValue.GetHashCode();

  public static bool operator ==(Rgb565 left, Rgb565 right) => left.Equals(right);
  public static bool operator !=(Rgb565 left, Rgb565 right) => !left.Equals(right);
}

