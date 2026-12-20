using System;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.data;

/// <summary>
///   4-byte ASCII FourCC tag stored in stream byte order regardless of endianness.
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct FourCc
    : IBinaryConvertible,
      IEquatable<FourCc> {
  public byte B0 { get; set; }
  public byte B1 { get; set; }
  public byte B2 { get; set; }
  public byte B3 { get; set; }

  public FourCc(byte b0, byte b1, byte b2, byte b3) {
    this.B0 = b0;
    this.B1 = b1;
    this.B2 = b2;
    this.B3 = b3;
  }

  public FourCc(string ascii) {
    if (ascii == null || ascii.Length != 4) {
      throw new ArgumentException(
          "FourCc string must be exactly 4 characters long.",
          nameof(ascii));
    }

    for (var i = 0; i < 4; ++i) {
      if (ascii[i] > 0x7F) {
        throw new ArgumentOutOfRangeException(
            nameof(ascii),
            "FourCc characters must be 7-bit ASCII.");
      }
    }

    this.B0 = (byte) ascii[0];
    this.B1 = (byte) ascii[1];
    this.B2 = (byte) ascii[2];
    this.B3 = (byte) ascii[3];
  }

  public static FourCc FromLittleEndianUInt32(uint value)
    => new(
        (byte) (value & 0xFF),
        (byte) ((value >> 8) & 0xFF),
        (byte) ((value >> 16) & 0xFF),
        (byte) ((value >> 24) & 0xFF));

  public static FourCc FromBigEndianUInt32(uint value)
    => new(
        (byte) ((value >> 24) & 0xFF),
        (byte) ((value >> 16) & 0xFF),
        (byte) ((value >> 8) & 0xFF),
        (byte) (value & 0xFF));

  public uint ToLittleEndianUInt32()
    => (uint) this.B0 |
       ((uint) this.B1 << 8) |
       ((uint) this.B2 << 16) |
       ((uint) this.B3 << 24);

  public uint ToBigEndianUInt32()
    => ((uint) this.B0 << 24) |
       ((uint) this.B1 << 16) |
       ((uint) this.B2 << 8) |
       (uint) this.B3;

  public string ToAsciiString() {
#if NET8_0_OR_GREATER
    return string.Create(
        4,
        this,
        static (chars, value) => {
          chars[0] = (char) value.B0;
          chars[1] = (char) value.B1;
          chars[2] = (char) value.B2;
          chars[3] = (char) value.B3;
        });
#else
    unsafe {
      char* chars = stackalloc char[4];
      chars[0] = (char) this.B0;
      chars[1] = (char) this.B1;
      chars[2] = (char) this.B2;
      chars[3] = (char) this.B3;
      return new string(chars, 0, 4);
    }
#endif
  }

  public override string ToString() => this.ToAsciiString();

  public bool Equals(FourCc other)
    => this.B0 == other.B0 &&
       this.B1 == other.B1 &&
       this.B2 == other.B2 &&
       this.B3 == other.B3;

  public override bool Equals(object? obj)
    => obj is FourCc other && this.Equals(other);

  public override int GetHashCode()
    => unchecked((int) this.ToLittleEndianUInt32());

  public static bool operator ==(FourCc left, FourCc right) => left.Equals(right);
  public static bool operator !=(FourCc left, FourCc right) => !left.Equals(right);

  public static implicit operator FourCc(string ascii) => new(ascii);
  public static explicit operator string(FourCc value) => value.ToAsciiString();
}
