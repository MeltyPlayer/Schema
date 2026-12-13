using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.math;

/// <summary>2-component 16-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector2s
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector2s> {
  public short X { get; set; }
  public short Y { get; set; }

  public Vector2s(short x, short y) {
    this.X = x;
    this.Y = y;
  }

  public Vector2 ToVector2() => new(this.X, this.Y);

  public bool Equals(Vector2s other) => this.X == other.X && this.Y == other.Y;
  public override bool Equals(object? obj) => obj is Vector2s other && this.Equals(other);
  public override int GetHashCode() => (this.X << 16) | (ushort) this.Y;
  public override string ToString() => $"<{this.X}, {this.Y}>";
  public static bool operator ==(Vector2s left, Vector2s right) => left.Equals(right);
  public static bool operator !=(Vector2s left, Vector2s right) => !left.Equals(right);
}

/// <summary>3-component 16-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector3s
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector3s> {
  public short X { get; set; }
  public short Y { get; set; }
  public short Z { get; set; }

  public Vector3s(short x, short y, short z) {
    this.X = x;
    this.Y = y;
    this.Z = z;
  }

  public Vector3 ToVector3() => new(this.X, this.Y, this.Z);

  public bool Equals(Vector3s other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z;
  public override bool Equals(object? obj) => obj is Vector3s other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = (int) this.X;
      h = (h * 397) ^ this.Y;
      h = (h * 397) ^ this.Z;
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}>";
  public static bool operator ==(Vector3s left, Vector3s right) => left.Equals(right);
  public static bool operator !=(Vector3s left, Vector3s right) => !left.Equals(right);
}

/// <summary>4-component 16-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector4s
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector4s> {
  public short X { get; set; }
  public short Y { get; set; }
  public short Z { get; set; }
  public short W { get; set; }

  public Vector4s(short x, short y, short z, short w) {
    this.X = x;
    this.Y = y;
    this.Z = z;
    this.W = w;
  }

  public Vector4 ToVector4() => new(this.X, this.Y, this.Z, this.W);

  public bool Equals(Vector4s other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z && this.W == other.W;
  public override bool Equals(object? obj) => obj is Vector4s other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = (int) this.X;
      h = (h * 397) ^ this.Y;
      h = (h * 397) ^ this.Z;
      h = (h * 397) ^ this.W;
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}, {this.W}>";
  public static bool operator ==(Vector4s left, Vector4s right) => left.Equals(right);
  public static bool operator !=(Vector4s left, Vector4s right) => !left.Equals(right);
}

