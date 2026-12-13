using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.math;

/// <summary>2-component 8-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector2b
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector2b> {
  public sbyte X { get; set; }
  public sbyte Y { get; set; }

  public Vector2b(sbyte x, sbyte y) {
    this.X = x;
    this.Y = y;
  }

  public Vector2 ToVector2() => new(this.X, this.Y);

  public bool Equals(Vector2b other) => this.X == other.X && this.Y == other.Y;
  public override bool Equals(object? obj) => obj is Vector2b other && this.Equals(other);
  public override int GetHashCode() => ((byte) this.X << 8) | (byte) this.Y;
  public override string ToString() => $"<{this.X}, {this.Y}>";
  public static bool operator ==(Vector2b left, Vector2b right) => left.Equals(right);
  public static bool operator !=(Vector2b left, Vector2b right) => !left.Equals(right);
}

/// <summary>3-component 8-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector3b
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector3b> {
  public sbyte X { get; set; }
  public sbyte Y { get; set; }
  public sbyte Z { get; set; }

  public Vector3b(sbyte x, sbyte y, sbyte z) {
    this.X = x;
    this.Y = y;
    this.Z = z;
  }

  public Vector3 ToVector3() => new(this.X, this.Y, this.Z);

  public bool Equals(Vector3b other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z;
  public override bool Equals(object? obj) => obj is Vector3b other && this.Equals(other);
  public override int GetHashCode()
    => ((byte) this.X << 16) | ((byte) this.Y << 8) | (byte) this.Z;
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}>";
  public static bool operator ==(Vector3b left, Vector3b right) => left.Equals(right);
  public static bool operator !=(Vector3b left, Vector3b right) => !left.Equals(right);
}

/// <summary>4-component 8-bit signed integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector4b
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector4b> {
  public sbyte X { get; set; }
  public sbyte Y { get; set; }
  public sbyte Z { get; set; }
  public sbyte W { get; set; }

  public Vector4b(sbyte x, sbyte y, sbyte z, sbyte w) {
    this.X = x;
    this.Y = y;
    this.Z = z;
    this.W = w;
  }

  public Vector4 ToVector4() => new(this.X, this.Y, this.Z, this.W);

  public bool Equals(Vector4b other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z && this.W == other.W;
  public override bool Equals(object? obj) => obj is Vector4b other && this.Equals(other);
  public override int GetHashCode()
    => unchecked(((byte) this.X << 24) | ((byte) this.Y << 16) | ((byte) this.Z << 8) | (byte) this.W);
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}, {this.W}>";
  public static bool operator ==(Vector4b left, Vector4b right) => left.Equals(right);
  public static bool operator !=(Vector4b left, Vector4b right) => !left.Equals(right);
}

