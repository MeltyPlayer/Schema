using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.math;

/// <summary>2-component 64-bit IEEE double-precision floating-point vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector2d
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector2d> {
  public double X { get; set; }
  public double Y { get; set; }

  public Vector2d(double x, double y) {
    this.X = x;
    this.Y = y;
  }

  public Vector2 ToVector2() => new((float) this.X, (float) this.Y);

  public bool Equals(Vector2d other) => this.X == other.X && this.Y == other.Y;
  public override bool Equals(object? obj) => obj is Vector2d other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = this.X.GetHashCode();
      h = (h * 397) ^ this.Y.GetHashCode();
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}>";
  public static bool operator ==(Vector2d left, Vector2d right) => left.Equals(right);
  public static bool operator !=(Vector2d left, Vector2d right) => !left.Equals(right);
}

/// <summary>3-component 64-bit IEEE double-precision floating-point vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector3d
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector3d> {
  public double X { get; set; }
  public double Y { get; set; }
  public double Z { get; set; }

  public Vector3d(double x, double y, double z) {
    this.X = x;
    this.Y = y;
    this.Z = z;
  }

  public Vector3 ToVector3() => new((float) this.X, (float) this.Y, (float) this.Z);

  public bool Equals(Vector3d other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z;
  public override bool Equals(object? obj) => obj is Vector3d other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = this.X.GetHashCode();
      h = (h * 397) ^ this.Y.GetHashCode();
      h = (h * 397) ^ this.Z.GetHashCode();
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}>";
  public static bool operator ==(Vector3d left, Vector3d right) => left.Equals(right);
  public static bool operator !=(Vector3d left, Vector3d right) => !left.Equals(right);
}

/// <summary>4-component 64-bit IEEE double-precision floating-point vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector4d
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector4d> {
  public double X { get; set; }
  public double Y { get; set; }
  public double Z { get; set; }
  public double W { get; set; }

  public Vector4d(double x, double y, double z, double w) {
    this.X = x;
    this.Y = y;
    this.Z = z;
    this.W = w;
  }

  public Vector4 ToVector4() => new((float) this.X, (float) this.Y, (float) this.Z, (float) this.W);

  public bool Equals(Vector4d other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z && this.W == other.W;
  public override bool Equals(object? obj) => obj is Vector4d other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = this.X.GetHashCode();
      h = (h * 397) ^ this.Y.GetHashCode();
      h = (h * 397) ^ this.Z.GetHashCode();
      h = (h * 397) ^ this.W.GetHashCode();
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}, {this.W}>";
  public static bool operator ==(Vector4d left, Vector4d right) => left.Equals(right);
  public static bool operator !=(Vector4d left, Vector4d right) => !left.Equals(right);
}

