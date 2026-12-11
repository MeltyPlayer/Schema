using System;


namespace schema.binary;

public enum SchemaIntegerType {
  Undefined,

  Byte,
  SByte,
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
  Vlq
}

public static class SchemaIntegerTypeExtensions {
  public static SchemaNumberType AsNumberType(this SchemaIntegerType type)
    => type switch {
        SchemaIntegerType.SByte => SchemaNumberType.SByte,
        SchemaIntegerType.Byte => SchemaNumberType.Byte,
        SchemaIntegerType.Int16 => SchemaNumberType.Int16,
        SchemaIntegerType.UInt16 => SchemaNumberType.UInt16,
        SchemaIntegerType.Int24 => SchemaNumberType.Int24,
        SchemaIntegerType.UInt24 => SchemaNumberType.UInt24,
        SchemaIntegerType.Int32 => SchemaNumberType.Int32,
        SchemaIntegerType.UInt32 => SchemaNumberType.UInt32,
        SchemaIntegerType.Int64 => SchemaNumberType.Int64,
        SchemaIntegerType.UInt64 => SchemaNumberType.UInt64,
        SchemaIntegerType.ULeb128 => SchemaNumberType.ULeb128,
        SchemaIntegerType.SLeb128 => SchemaNumberType.SLeb128,
        SchemaIntegerType.Vlq => SchemaNumberType.Vlq,
        SchemaIntegerType.Undefined => SchemaNumberType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

  public static SchemaPrimitiveType AsPrimitiveType(
      this SchemaIntegerType type)
    => type.AsNumberType().AsPrimitiveType();

  public static bool CanAcceptAnInt32(this SchemaIntegerType type)
    => type switch {
        SchemaIntegerType.Byte   => false,
        SchemaIntegerType.SByte  => false,
        SchemaIntegerType.Int16  => false,
        SchemaIntegerType.UInt16 => false,
        SchemaIntegerType.Int24  => false,
        SchemaIntegerType.UInt24 => true,
        SchemaIntegerType.Int32  => true,
        SchemaIntegerType.UInt32 => false,
        SchemaIntegerType.Int64  => true,
        SchemaIntegerType.UInt64 => false,
        SchemaIntegerType.SLeb128 => true,
        SchemaIntegerType.ULeb128 => false,
        SchemaIntegerType.Vlq    => false,
        _                        => false,
    };

  public static bool CanBeStoredInAnInt32(this SchemaIntegerType type)
    => type switch {
        SchemaIntegerType.Byte   => true,
        SchemaIntegerType.SByte  => true,
        SchemaIntegerType.Int16  => true,
        SchemaIntegerType.UInt16 => true,
        SchemaIntegerType.Int24  => false,
        SchemaIntegerType.UInt24 => true,
        SchemaIntegerType.Int32  => true,
        SchemaIntegerType.UInt32 => false,
        SchemaIntegerType.Int64  => false,
        SchemaIntegerType.UInt64 => false,
        _                        => false,
    };
}