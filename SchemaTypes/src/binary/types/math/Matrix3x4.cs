using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.math;

/// <summary>
///   3x4 row-major single-precision floating-point matrix (3 rows, 4 columns).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Matrix3x4
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Matrix3x4> {
  public float M11 { get; set; }
  public float M12 { get; set; }
  public float M13 { get; set; }
  public float M14 { get; set; }

  public float M21 { get; set; }
  public float M22 { get; set; }
  public float M23 { get; set; }
  public float M24 { get; set; }

  public float M31 { get; set; }
  public float M32 { get; set; }
  public float M33 { get; set; }
  public float M34 { get; set; }

  public Matrix3x4(
      float m11, float m12, float m13, float m14,
      float m21, float m22, float m23, float m24,
      float m31, float m32, float m33, float m34) {
    this.M11 = m11; this.M12 = m12; this.M13 = m13; this.M14 = m14;
    this.M21 = m21; this.M22 = m22; this.M23 = m23; this.M24 = m24;
    this.M31 = m31; this.M32 = m32; this.M33 = m33; this.M34 = m34;
  }

  public static Matrix3x4 Identity => new(
      1f, 0f, 0f, 0f,
      0f, 1f, 0f, 0f,
      0f, 0f, 1f, 0f);

  public Matrix4x3 TransposeTo4x3()
    => new(
        this.M11, this.M21, this.M31,
        this.M12, this.M22, this.M32,
        this.M13, this.M23, this.M33,
        this.M14, this.M24, this.M34);

  public Matrix4x4 ToMatrix4x4()
    => new(
        this.M11, this.M12, this.M13, this.M14,
        this.M21, this.M22, this.M23, this.M24,
        this.M31, this.M32, this.M33, this.M34,
        0f,       0f,       0f,       1f);

  public bool Equals(Matrix3x4 other)
    => this.M11 == other.M11 && this.M12 == other.M12 && this.M13 == other.M13 && this.M14 == other.M14 &&
       this.M21 == other.M21 && this.M22 == other.M22 && this.M23 == other.M23 && this.M24 == other.M24 &&
       this.M31 == other.M31 && this.M32 == other.M32 && this.M33 == other.M33 && this.M34 == other.M34;

  public override bool Equals(object? obj)
    => obj is Matrix3x4 other && this.Equals(other);

  public override int GetHashCode() {
    unchecked {
      var h = this.M11.GetHashCode();
      h = (h * 397) ^ this.M22.GetHashCode();
      h = (h * 397) ^ this.M33.GetHashCode();
      h = (h * 397) ^ this.M34.GetHashCode();
      return h;
    }
  }

  public static bool operator ==(Matrix3x4 left, Matrix3x4 right) => left.Equals(right);
  public static bool operator !=(Matrix3x4 left, Matrix3x4 right) => !left.Equals(right);
}

