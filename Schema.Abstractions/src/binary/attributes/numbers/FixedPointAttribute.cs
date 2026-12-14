using System;


namespace schema.binary.attributes;

/// <summary>
///   Reads and writes a floating-point member as a packed Q-format fixed-point integer with the specified bit counts.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class FixedPointAttribute(
    int signBits,
    int integerBits,
    int fractionBits) : Attribute {
  public int SignBits { get; set; } = signBits;
  public int IntegerBits { get; set; } = integerBits;
  public int FractionBits { get; set; } = fractionBits;

  public IntegerType IntegerType
    => (this.SignBits + this.IntegerBits + this.FractionBits) switch {
        <= 8  => IntegerType.Byte,
        <= 16 => IntegerType.UInt16,
        <= 24 => IntegerType.UInt24,
        <= 32 => IntegerType.UInt32,
        <= 64 => IntegerType.UInt64,
        _     => IntegerType.Undefined,
    };
}