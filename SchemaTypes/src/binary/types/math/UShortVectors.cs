using System;
using System.Numerics;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.math;

/// <summary>2-component 16-bit unsigned integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector2us
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector2us> {
  public ushort X { get; set; }
  public ushort Y { get; set; }

  public Vector2us(ushort x, ushort y) {
    this.X = x;
    this.Y = y;
  }

  public Vector2 ToVector2() => new(this.X, this.Y);

  public bool Equals(Vector2us other) => this.X == other.X && this.Y == other.Y;
  public override bool Equals(object? obj) => obj is Vector2us other && this.Equals(other);
  public override int GetHashCode() => (this.X << 16) | this.Y;
  public override string ToString() => $"<{this.X}, {this.Y}>";
  public static bool operator ==(Vector2us left, Vector2us right) => left.Equals(right);
  public static bool operator !=(Vector2us left, Vector2us right) => !left.Equals(right);
}

/// <summary>3-component 16-bit unsigned integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector3us
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector3us> {
  public ushort X { get; set; }
  public ushort Y { get; set; }
  public ushort Z { get; set; }

  public Vector3us(ushort x, ushort y, ushort z) {
    this.X = x;
    this.Y = y;
    this.Z = z;
  }

  public Vector3 ToVector3() => new(this.X, this.Y, this.Z);

  public bool Equals(Vector3us other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z;
  public override bool Equals(object? obj) => obj is Vector3us other && this.Equals(other);
  public override int GetHashCode() {
    unchecked {
      var h = (int) this.X;
      h = (h * 397) ^ this.Y;
      h = (h * 397) ^ this.Z;
      return h;
    }
  }
  public override string ToString() => $"<{this.X}, {this.Y}, {this.Z}>";
  public static bool operator ==(Vector3us left, Vector3us right) => left.Equals(right);
  public static bool operator !=(Vector3us left, Vector3us right) => !left.Equals(right);
}

/// <summary>4-component 16-bit unsigned integer vector.</summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct Vector4us
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<Vector4us> {
  public ushort X { get; set; }
  public ushort Y { get; set; }
  public ushort Z { get; set; }
  public ushort W { get; set; }

  public Vector4us(ushort x, ushort y, ushort z, ushort w) {
    this.X = x;
    this.Y = y;
    this.Z = z;
    this.W = w;
  }

  public Vector4 ToVector4() => new(this.X, this.Y, this.Z, this.W);

  public bool Equals(Vector4us other)
    => this.X == other.X && this.Y == other.Y && this.Z == other.Z && this.W == other.W;
  public override bool Equals(object? obj) => obj is Vector4us other && this.Equals(other);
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
  public static bool operator ==(Vector4us left, Vector4us right) => left.Equals(right);
  public static bool operator !=(Vector4us left, Vector4us right) => !left.Equals(right);
}

