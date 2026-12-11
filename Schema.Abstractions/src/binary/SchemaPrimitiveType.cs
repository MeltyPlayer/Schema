using System;


namespace schema.binary;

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
  public static SchemaNumberType AsNumberType(this SchemaPrimitiveType type)
    => type switch {
        SchemaPrimitiveType.SByte => SchemaNumberType.SByte,
        SchemaPrimitiveType.Byte => SchemaNumberType.Byte,
        SchemaPrimitiveType.Int16 => SchemaNumberType.Int16,
        SchemaPrimitiveType.UInt16 => SchemaNumberType.UInt16,
        SchemaPrimitiveType.Int24 => SchemaNumberType.Int24,
        SchemaPrimitiveType.UInt24 => SchemaNumberType.UInt24,
        SchemaPrimitiveType.Int32 => SchemaNumberType.Int32,
        SchemaPrimitiveType.UInt32 => SchemaNumberType.UInt32,
        SchemaPrimitiveType.Int64 => SchemaNumberType.Int64,
        SchemaPrimitiveType.UInt64 => SchemaNumberType.UInt64,
        SchemaPrimitiveType.ULeb128 => SchemaNumberType.ULeb128,
        SchemaPrimitiveType.SLeb128 => SchemaNumberType.SLeb128,
        SchemaPrimitiveType.Vlq => SchemaNumberType.Vlq,
        SchemaPrimitiveType.Half => SchemaNumberType.Half,
        SchemaPrimitiveType.SystemHalf => SchemaNumberType.Half,
        SchemaPrimitiveType.Single => SchemaNumberType.Single,
        SchemaPrimitiveType.Double => SchemaNumberType.Double,
        SchemaPrimitiveType.SNorm8 => SchemaNumberType.SNorm8,
        SchemaPrimitiveType.UNorm8 => SchemaNumberType.UNorm8,
        SchemaPrimitiveType.SNorm16 => SchemaNumberType.SNorm16,
        SchemaPrimitiveType.UNorm16 => SchemaNumberType.UNorm16,
        SchemaPrimitiveType.Int128 => SchemaNumberType.Undefined,
        SchemaPrimitiveType.UInt128 => SchemaNumberType.Undefined,
        SchemaPrimitiveType.Decimal => SchemaNumberType.Undefined,
        SchemaPrimitiveType.Undefined => SchemaNumberType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

  public static SchemaIntegerType AsIntegerType(this SchemaPrimitiveType type)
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
        SchemaPrimitiveType.Half    => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.SNorm8  => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.UNorm8  => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.UNorm16 => SchemaPrimitiveType.Single,
        SchemaPrimitiveType.SNorm16 => SchemaPrimitiveType.Single,
        _                           => type
    };
}