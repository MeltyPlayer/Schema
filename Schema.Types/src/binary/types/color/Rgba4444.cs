using System;
using System.Numerics;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   Packed 16-bit RGBA4444 color (<c>0xRRRRGGGGBBBBAAAA</c>).
/// </summary>
[BitFieldSchema(typeof(ushort), BitOrder.LsbFirst)]
public partial struct Rgba4444
    : IBinaryConvertible,
      IEquatable<Rgba4444> {
  [Bits(4)]
  public partial byte A { get; set; }

  [Bits(4)]
  public partial byte B { get; set; }

  [Bits(4)]
  public partial byte G { get; set; }

  [Bits(4)]
  public partial byte R { get; set; }

  public Rgba4444(byte r, byte g, byte b, byte a = 15)
    => this.RawValue =
        (ushort) ((a & 0xF) |
                  ((b & 0xF) << 4) |
                  ((g & 0xF) << 8) |
                  ((r & 0xF) << 12));

  public static Rgba4444 FromRgba32(byte r, byte g, byte b, byte a = 255)
    => new((byte) (r >> 4), (byte) (g >> 4), (byte) (b >> 4), (byte) (a >> 4));

  public Rgba32 ToRgba32()
    => new(
        ColorConversionHelper.Expand4To8(this.R),
        ColorConversionHelper.Expand4To8(this.G),
        ColorConversionHelper.Expand4To8(this.B),
        ColorConversionHelper.Expand4To8(this.A));

  public Vector4 ToVector4()
    => new(this.R / 15f, this.G / 15f, this.B / 15f, this.A / 15f);

  public bool Equals(Rgba4444 other) => this.RawValue == other.RawValue;
  public override bool Equals(object? obj)
    => obj is Rgba4444 other && this.Equals(other);
  public override int GetHashCode() => this.RawValue.GetHashCode();

  public static bool operator ==(Rgba4444 left, Rgba4444 right) => left.Equals(right);
  public static bool operator !=(Rgba4444 left, Rgba4444 right) => !left.Equals(right);
}

