using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   32-bit unpacked ARGB color (A, R, G, B bytes).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Argb32
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Argb32> {
  public byte A { get; set; }
  public byte R { get; set; }
  public byte G { get; set; }
  public byte B { get; set; }

  public Argb32(byte r, byte g, byte b, byte a = 255) {
    this.A = a;
    this.R = r;
    this.G = g;
    this.B = b;
  }

  public static Argb32 FromRgba32(Rgba32 rgba) => new(rgba.R, rgba.G, rgba.B, rgba.A);

  public Rgba32 ToRgba32() => new(this.R, this.G, this.B, this.A);

  public Vector4 ToVector4()
    => new(this.R / 255f, this.G / 255f, this.B / 255f, this.A / 255f);

  public bool Equals(Argb32 other)
    => this.A == other.A && this.R == other.R && this.G == other.G && this.B == other.B;

  public override bool Equals(object? obj)
    => obj is Argb32 other && this.Equals(other);

  public override int GetHashCode()
    => unchecked((this.A << 24) | (this.R << 16) | (this.G << 8) | this.B);

  public override string ToString()
    => $"#{this.R:X2}{this.G:X2}{this.B:X2}{this.A:X2}";

  public static bool operator ==(Argb32 left, Argb32 right) => left.Equals(right);
  public static bool operator !=(Argb32 left, Argb32 right) => !left.Equals(right);
}

