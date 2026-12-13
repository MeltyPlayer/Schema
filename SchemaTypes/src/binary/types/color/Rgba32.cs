using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   32-bit unpacked RGBA color (R, G, B, A bytes).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Rgba32
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Rgba32> {
  public byte R { get; set; }
  public byte G { get; set; }
  public byte B { get; set; }
  public byte A { get; set; }

  public Rgba32(byte r, byte g, byte b, byte a = 255) {
    this.R = r;
    this.G = g;
    this.B = b;
    this.A = a;
  }

  public static Rgba32 FromNormalized(float r, float g, float b, float a = 1f)
    => new(
        ColorConversionHelper.NormalizedToByte(r),
        ColorConversionHelper.NormalizedToByte(g),
        ColorConversionHelper.NormalizedToByte(b),
        ColorConversionHelper.NormalizedToByte(a));

  public Vector4 ToVector4()
    => new(this.R / 255f, this.G / 255f, this.B / 255f, this.A / 255f);

  public bool Equals(Rgba32 other)
    => this.R == other.R && this.G == other.G && this.B == other.B && this.A == other.A;

  public override bool Equals(object? obj)
    => obj is Rgba32 other && this.Equals(other);

  public override int GetHashCode()
    => unchecked((this.R << 24) | (this.G << 16) | (this.B << 8) | this.A);

  public override string ToString()
    => $"#{this.R:X2}{this.G:X2}{this.B:X2}{this.A:X2}";

  public static bool operator ==(Rgba32 left, Rgba32 right) => left.Equals(right);
  public static bool operator !=(Rgba32 left, Rgba32 right) => !left.Equals(right);
}

