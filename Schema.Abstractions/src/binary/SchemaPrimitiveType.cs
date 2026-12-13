using System;


namespace schema.binary;

/// <summary>
///   Identifies primitive C# and binary wire value types supported by Schema.
/// </summary>
public enum SchemaPrimitiveType {
  Undefined,

  Boolean,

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
  Int128,
  UInt128,

  SystemHalf,
  Half,
  Single,
  Double,
  Decimal,

  SNorm8,
  UNorm8,

  SNorm16,
  UNorm16,

  Char,

  Enum,
}

public static class SchemaPrimitiveTypeExtensions {
  public static NumberType AsNumberType(this SchemaPrimitiveType type)
    => type switch {
        SchemaPrimitiveType.SByte => NumberType.SByte,
        SchemaPrimitiveType.Byte => NumberType.Byte,
        SchemaPrimitiveType.Int16 => NumberType.Int16,
        SchemaPrimitiveType.UInt16 => NumberType.UInt16,
        SchemaPrimitiveType.Int24 => NumberType.Int24,
        SchemaPrimitiveType.UInt24 => NumberType.UInt24,
        SchemaPrimitiveType.Int32 => NumberType.Int32,
        SchemaPrimitiveType.UInt32 => NumberType.UInt32,
        SchemaPrimitiveType.Int64 => NumberType.Int64,
        SchemaPrimitiveType.UInt64 => NumberType.UInt64,
        SchemaPrimitiveType.ULeb128 => NumberType.ULeb128,
        SchemaPrimitiveType.SLeb128 => NumberType.SLeb128,
        SchemaPrimitiveType.Vlq => NumberType.Vlq,
        SchemaPrimitiveType.ZigZag32 => NumberType.ZigZag32,
        SchemaPrimitiveType.ZigZag64 => NumberType.ZigZag64,
        SchemaPrimitiveType.Half => NumberType.Half,
        SchemaPrimitiveType.SystemHalf => NumberType.Half,
        SchemaPrimitiveType.Single => NumberType.Single,
        SchemaPrimitiveType.Double => NumberType.Double,
        SchemaPrimitiveType.SNorm8 => NumberType.SNorm8,
        SchemaPrimitiveType.UNorm8 => NumberType.UNorm8,
        SchemaPrimitiveType.SNorm16 => NumberType.SNorm16,
        SchemaPrimitiveType.UNorm16 => NumberType.UNorm16,
        SchemaPrimitiveType.Int128 => NumberType.Undefined,
        SchemaPrimitiveType.UInt128 => NumberType.Undefined,
        SchemaPrimitiveType.Decimal => NumberType.Undefined,
        SchemaPrimitiveType.Undefined => NumberType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

  public static IntegerType AsIntegerType(this SchemaPrimitiveType type)
    => type.AsNumberType().AsIntegerType();

  public static bool CanBeReadAsNumber(this SchemaPrimitiveType type)
    => type switch {
        SchemaPrimitiveType.Boolean => false,
        SchemaPrimitiveType.SByte   => true,
        SchemaPrimitiveType.Byte    => true,
        SchemaPrimitiveType.Int16   => true,
        SchemaPrimitiveType.UInt16  => true,
        SchemaPrimitiveType.Int24   => true,
        SchemaPrimitiveType.UInt24  => true,
        SchemaPrimitiveType.Int32   => true,
        SchemaPrimitiveType.UInt32  => true,
        SchemaPrimitiveType.Int64   => true,
        SchemaPrimitiveType.UInt64  => true,
        SchemaPrimitiveType.ULeb128 => true,
        SchemaPrimitiveType.SLeb128 => true,
        SchemaPrimitiveType.Vlq     => true,
        SchemaPrimitiveType.ZigZag32 => true,
        SchemaPrimitiveType.ZigZag64 => true,
        SchemaPrimitiveType.Int128  => false,
        SchemaPrimitiveType.UInt128 => false,
        SchemaPrimitiveType.SystemHalf => false,
        SchemaPrimitiveType.Half    => true,
        SchemaPrimitiveType.Single  => true,
        SchemaPrimitiveType.Double  => true,
        SchemaPrimitiveType.Decimal => false,
        SchemaPrimitiveType.SNorm8     => true,
        SchemaPrimitiveType.UNorm8     => true,
        SchemaPrimitiveType.SNorm16    => true,
        SchemaPrimitiveType.UNorm16    => true,
        SchemaPrimitiveType.Enum    => false,

        SchemaPrimitiveType.Char      => false,
        SchemaPrimitiveType.Undefined => false,
        _                             => throw new NotImplementedException(),
    };

  public static bool CanBeReadAsInteger(this SchemaPrimitiveType type)
    => type switch {
        SchemaPrimitiveType.Boolean => true,
        SchemaPrimitiveType.SByte   => true,
        SchemaPrimitiveType.Byte    => true,
        SchemaPrimitiveType.Int16   => true,
        SchemaPrimitiveType.UInt16  => true,
        SchemaPrimitiveType.Int24   => true,
        SchemaPrimitiveType.UInt24  => true,
        SchemaPrimitiveType.Int32   => true,
        SchemaPrimitiveType.UInt32  => true,
        SchemaPrimitiveType.Int64   => true,
        SchemaPrimitiveType.UInt64  => true,
        SchemaPrimitiveType.ULeb128 => true,
        SchemaPrimitiveType.SLeb128 => true,
        SchemaPrimitiveType.Vlq     => true,
        SchemaPrimitiveType.ZigZag32 => true,
        SchemaPrimitiveType.ZigZag64 => true,
        SchemaPrimitiveType.Int128  => false,
        SchemaPrimitiveType.UInt128 => false,
        SchemaPrimitiveType.SystemHalf => false,
        SchemaPrimitiveType.Half    => true,
        SchemaPrimitiveType.Single  => true,
        SchemaPrimitiveType.Double  => true,
        SchemaPrimitiveType.Decimal => false,
        SchemaPrimitiveType.SNorm8     => true,
        SchemaPrimitiveType.UNorm8     => true,
        SchemaPrimitiveType.SNorm16    => true,
        SchemaPrimitiveType.UNorm16    => true,
        SchemaPrimitiveType.Enum    => true,

        SchemaPrimitiveType.Char      => false,
        SchemaPrimitiveType.Undefined => false,
        _                             => throw new NotImplementedException(),
    };

  public static SchemaPrimitiveType GetUnderlyingPrimitiveType(
      this SchemaPrimitiveType type)
    => type switch {
        SchemaPrimitiveType.Int24   => SchemaPrimitiveType.Int32,
        SchemaPrimitiveType.UInt24  => SchemaPrimitiveType.UInt32,
        SchemaPrimitiveType.ULeb128 => SchemaPrimitiveType.UInt64,
        SchemaPrimitiveType.SLeb128 => SchemaPrimitiveType.Int64,
        SchemaPrimitiveType.Vlq     => SchemaPrimitiveType.UInt64,
        SchemaPrimitiveType.ZigZag32 => SchemaPrimitiveType.Int32,
        SchemaPrimitiveType.ZigZag64 => SchemaPrimitiveType.Int64,
        SchemaPrimitiveType.Half    => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.SNorm8  => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.UNorm8  => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.UNorm16 => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.SNorm16 => SchemaPrimitiveType.Single,
        _                           => type
    };
}