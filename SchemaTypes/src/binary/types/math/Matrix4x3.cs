using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.math;

/// <summary>
///   4x3 row-major single-precision floating-point matrix (4 rows, 3 columns).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Matrix4x3
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Matrix4x3> {
  public float M11 { get; set; }
  public float M12 { get; set; }
  public float M13 { get; set; }

  public float M21 { get; set; }
  public float M22 { get; set; }
  public float M23 { get; set; }

  public float M31 { get; set; }
  public float M32 { get; set; }
  public float M33 { get; set; }

  public float M41 { get; set; }
  public float M42 { get; set; }
  public float M43 { get; set; }

  public Matrix4x3(
      float m11, float m12, float m13,
      float m21, float m22, float m23,
      float m31, float m32, float m33,
      float m41, float m42, float m43) {
    this.M11 = m11; this.M12 = m12; this.M13 = m13;
    this.M21 = m21; this.M22 = m22; this.M23 = m23;
    this.M31 = m31; this.M32 = m32; this.M33 = m33;
    this.M41 = m41; this.M42 = m42; this.M43 = m43;
  }

  public static Matrix4x3 Identity => new(
      1f, 0f, 0f,
      0f, 1f, 0f,
      0f, 0f, 1f,
      0f, 0f, 0f);

  public Matrix3x4 TransposeTo3x4()
    => new(
        this.M11, this.M21, this.M31, this.M41,
        this.M12, this.M22, this.M32, this.M42,
        this.M13, this.M23, this.M33, this.M43);

  public Matrix4x4 ToMatrix4x4()
    => new(
        this.M11, this.M12, this.M13, 0f,
        this.M21, this.M22, this.M23, 0f,
        this.M31, this.M32, this.M33, 0f,
        this.M41, this.M42, this.M43, 1f);

  public bool Equals(Matrix4x3 other)
    => this.M11 == other.M11 && this.M12 == other.M12 && this.M13 == other.M13 &&
       this.M21 == other.M21 && this.M22 == other.M22 && this.M23 == other.M23 &&
       this.M31 == other.M31 && this.M32 == other.M32 && this.M33 == other.M33 &&
       this.M41 == other.M41 && this.M42 == other.M42 && this.M43 == other.M43;

  public override bool Equals(object? obj)
    => obj is Matrix4x3 other && this.Equals(other);

  public override int GetHashCode() {
    unchecked {
      var h = this.M11.GetHashCode();
      h = (h * 397) ^ this.M22.GetHashCode();
      h = (h * 397) ^ this.M33.GetHashCode();
      h = (h * 397) ^ this.M43.GetHashCode();
      return h;
    }
  }

  public static bool operator ==(Matrix4x3 left, Matrix4x3 right) => left.Equals(right);
  public static bool operator !=(Matrix4x3 left, Matrix4x3 right) => !left.Equals(right);
}

