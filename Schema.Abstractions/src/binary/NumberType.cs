using System;


namespace schema.binary;

/// <summary>
///   Specifies the binary wire numeric format (integers, floats, normalized values, or varints) used for a field or vector.
/// </summary>
public enum NumberType {
  Undefined,

  SByte,
  Byte,
  Int16,
  UInt16,
  Int24,
  UInt24,
  Int32,
  UInt32,
  Int64,
  UInt64,
  ULeb128,
  SLeb128,
  Vlq,
  ZigZag32,
  ZigZag64,

  Half,
  Single,
  Double,

  SNorm8,
  UNorm8,

  SNorm16,
  UNorm16,
}

public static class NumberTypeExtensions {
  public static IntegerType AsIntegerType(this NumberType type)
    => type switch {
        NumberType.SByte => IntegerType.SByte,
        NumberType.Byte => IntegerType.Byte,
        NumberType.Int16 => IntegerType.Int16,
        NumberType.UInt16 => IntegerType.UInt16,
        NumberType.Int24 => IntegerType.Int24,
        NumberType.UInt24 => IntegerType.UInt24,
        NumberType.Int32 => IntegerType.Int32,
        NumberType.UInt32 => IntegerType.UInt32,
        NumberType.Int64 => IntegerType.Int64,
        NumberType.UInt64 => IntegerType.UInt64,
        NumberType.ULeb128 => IntegerType.ULeb128,
        NumberType.SLeb128 => IntegerType.SLeb128,
        NumberType.Vlq => IntegerType.Vlq,
        NumberType.ZigZag32 => IntegerType.ZigZag32,
        NumberType.ZigZag64 => IntegerType.ZigZag64,
        NumberType.Undefined => IntegerType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

  public static SchemaPrimitiveType AsPrimitiveType(
      this NumberType type)
    => type switch {
        NumberType.SByte => SchemaPrimitiveType.SByte,
        NumberType.Byte => SchemaPrimitiveType.Byte,
        NumberType.Int16 => SchemaPrimitiveType.Int16,
        NumberType.UInt16 => SchemaPrimitiveType.UInt16,
        NumberType.Int24 => SchemaPrimitiveType.Int24,
        NumberType.UInt24 => SchemaPrimitiveType.UInt24,
        NumberType.Int32 => SchemaPrimitiveType.Int32,
        NumberType.UInt32 => SchemaPrimitiveType.UInt32,
        NumberType.Int64 => SchemaPrimitiveType.Int64,
        NumberType.UInt64 => SchemaPrimitiveType.UInt64,
        NumberType.ULeb128 => SchemaPrimitiveType.ULeb128,
        NumberType.SLeb128 => SchemaPrimitiveType.SLeb128,
        NumberType.Vlq => SchemaPrimitiveType.Vlq,
        NumberType.ZigZag32 => SchemaPrimitiveType.ZigZag32,
        NumberType.ZigZag64 => SchemaPrimitiveType.ZigZag64,
        NumberType.Half => SchemaPrimitiveType.Half,
        NumberType.Single => SchemaPrimitiveType.Single,
        NumberType.Double => SchemaPrimitiveType.Double,
        NumberType.SNorm8 => SchemaPrimitiveType.SNorm8,
        NumberType.UNorm8 => SchemaPrimitiveType.UNorm8,
        NumberType.SNorm16 => SchemaPrimitiveType.SNorm16,
        NumberType.UNorm16 => SchemaPrimitiveType.UNorm16,
        NumberType.Undefined => SchemaPrimitiveType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };
}