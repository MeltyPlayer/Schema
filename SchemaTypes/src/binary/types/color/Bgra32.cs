using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.color;

/// <summary>
///   32-bit unpacked BGRA color (B, G, R, A bytes).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Bgra32
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Bgra32> {
  public byte B { get; set; }
  public byte G { get; set; }
  public byte R { get; set; }
  public byte A { get; set; }

  public Bgra32(byte r, byte g, byte b, byte a = 255) {
    this.B = b;
    this.G = g;
    this.R = r;
    this.A = a;
  }

  public static Bgra32 FromRgba32(Rgba32 rgba) => new(rgba.R, rgba.G, rgba.B, rgba.A);

  public Rgba32 ToRgba32() => new(this.R, this.G, this.B, this.A);

  public Vector4 ToVector4()
    => new(this.R / 255f, this.G / 255f, this.B / 255f, this.A / 255f);

  public bool Equals(Bgra32 other)
    => this.B == other.B && this.G == other.G && this.R == other.R && this.A == other.A;

  public override bool Equals(object? obj)
    => obj is Bgra32 other && this.Equals(other);

  public override int GetHashCode()
    => unchecked((this.B << 24) | (this.G << 16) | (this.R << 8) | this.A);

  public override string ToString()
    => $"#{this.R:X2}{this.G:X2}{this.B:X2}{this.A:X2}";

  public static bool operator ==(Bgra32 left, Bgra32 right) => left.Equals(right);
  public static bool operator !=(Bgra32 left, Bgra32 right) => !left.Equals(right);
}

