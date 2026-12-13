using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.math;

/// <summary>2-component 32-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector2i
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector2i> {
  public int X { get; set; }
  public int Y { get; set; }

  public Vector2i(int x, int y) {
    this.X = x;
    this.Y = y;
  }

  public Vector2 ToVector2() => new(this.X, this.Y);

  public bool Equals(Vector2i other) => this.X == other.X && this.Y == other.Y;
  public override bool Equals(object? obj) => obj is Vector2i other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = this.X;
      h = (h * 397) ^ this.Y;
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}>";
  public static bool operator ==(Vector2i left, Vector2i right) => left.Equals(right);
  public static bool operator !=(Vector2i left, Vector2i right) => !left.Equals(right);
}

/// <summary>3-component 32-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector3i
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector3i> {
  public int X { get; set; }
  public int Y { get; set; }
  public int Z { get; set; }

  public Vector3i(int x, int y, int z) {
    this.X = x;
    this.Y = y;
    this.Z = z;
  }

  public Vector3 ToVector3() => new(this.X, this.Y, this.Z);

  public bool Equals(Vector3i other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z;
  public override bool Equals(object? obj) => obj is Vector3i other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = this.X;
      h = (h * 397) ^ this.Y;
      h = (h * 397) ^ this.Z;
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}>";
  public static bool operator ==(Vector3i left, Vector3i right) => left.Equals(right);
  public static bool operator !=(Vector3i left, Vector3i right) => !left.Equals(right);
}

/// <summary>4-component 32-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector4i
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector4i> {
  public int X { get; set; }
  public int Y { get; set; }
  public int Z { get; set; }
  public int W { get; set; }

  public Vector4i(int x, int y, int z, int w) {
    this.X = x;
    this.Y = y;
    this.Z = z;
    this.W = w;
  }

  public Vector4 ToVector4() => new(this.X, this.Y, this.Z, this.W);

  public bool Equals(Vector4i other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z && this.W == other.W;
  public override bool Equals(object? obj) => obj is Vector4i other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = this.X;
      h = (h * 397) ^ this.Y;
      h = (h * 397) ^ this.Z;
      h = (h * 397) ^ this.W;
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}, {this.W}>";
  public static bool operator ==(Vector4i left, Vector4i right) => left.Equals(right);
  public static bool operator !=(Vector4i left, Vector4i right) => !left.Equals(right);
}

