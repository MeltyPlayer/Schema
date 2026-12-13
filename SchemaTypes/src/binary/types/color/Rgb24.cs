using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   24-bit unpacked RGB color (R, G, B bytes).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Rgb24
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Rgb24> {
  public byte R { get; set; }
  public byte G { get; set; }
  public byte B { get; set; }

  public Rgb24(byte r, byte g, byte b) {
    this.R = r;
    this.G = g;
    this.B = b;
  }

  public static Rgb24 FromNormalized(float r, float g, float b)
    => new(
        ColorConversionHelper.NormalizedToByte(r),
        ColorConversionHelper.NormalizedToByte(g),
        ColorConversionHelper.NormalizedToByte(b));

  public Rgba32 ToRgba32(byte a = 255) => new(this.R, this.G, this.B, a);

  public Vector3 ToVector3()
    => new(this.R / 255f, this.G / 255f, this.B / 255f);

  public bool Equals(Rgb24 other)
    => this.R == other.R && this.G == other.G && this.B == other.B;

  public override bool Equals(object? obj)
    => obj is Rgb24 other && this.Equals(other);

  public override int GetHashCode()
    => (this.R << 16) | (this.G << 8) | this.B;

  public override string ToString()
    => $"#{this.R:X2}{this.G:X2}{this.B:X2}";

  public static bool operator ==(Rgb24 left, Rgb24 right) => left.Equals(right);
  public static bool operator !=(Rgb24 left, Rgb24 right) => !left.Equals(right);
}

