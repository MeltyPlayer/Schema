using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class FixedPointAttribute(
    int signBits,
    int integerBits,
    int fractionBits) : Attribute {
  public int SignBits { get; set; } = signBits;
  public int IntegerBits { get; set; } = integerBits;
  public int FractionBits { get; set; } = fractionBits;

  public SchemaIntegerType IntegerType
    => (this.SignBits + this.IntegerBits + this.FractionBits) switch {
        <= 8  => SchemaIntegerType.Byte,
        <= 16 => SchemaIntegerType.UInt16,
        <= 24 => SchemaIntegerType.UInt24,
        <= 32 => SchemaIntegerType.UInt32,
        <= 64 => SchemaIntegerType.UInt64,
    };
}