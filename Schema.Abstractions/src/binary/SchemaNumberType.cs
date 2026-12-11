using System;


namespace schema.binary;

public enum SchemaNumberType {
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

  Half,
  Single,
  Double,

  SNorm8,
  UNorm8,

  SNorm16,
  UNorm16,
}

public static class SchemaNumberTypeExtensions {
  public static SchemaIntegerType AsIntegerType(this SchemaNumberType type)
    => type switch {
        SchemaNumberType.SByte => SchemaIntegerType.SByte,
        SchemaNumberType.Byte => SchemaIntegerType.Byte,
        SchemaNumberType.Int16 => SchemaIntegerType.Int16,
        SchemaNumberType.UInt16 => SchemaIntegerType.UInt16,
        SchemaNumberType.Int24 => SchemaIntegerType.Int24,
        SchemaNumberType.UInt24 => SchemaIntegerType.UInt24,
        SchemaNumberType.Int32 => SchemaIntegerType.Int32,
        SchemaNumberType.UInt32 => SchemaIntegerType.UInt32,
        SchemaNumberType.Int64 => SchemaIntegerType.Int64,
        SchemaNumberType.UInt64 => SchemaIntegerType.UInt64,
        SchemaNumberType.ULeb128 => SchemaIntegerType.ULeb128,
        SchemaNumberType.SLeb128 => SchemaIntegerType.SLeb128,
        SchemaNumberType.Vlq => SchemaIntegerType.Vlq,
        SchemaNumberType.Undefined => SchemaIntegerType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

  public static SchemaPrimitiveType AsPrimitiveType(
      this SchemaNumberType type)
    => type switch {
        SchemaNumberType.SByte => SchemaPrimitiveType.SByte,
        SchemaNumberType.Byte => SchemaPrimitiveType.Byte,
        SchemaNumberType.Int16 => SchemaPrimitiveType.Int16,
        SchemaNumberType.UInt16 => SchemaPrimitiveType.UInt16,
        SchemaNumberType.Int24 => SchemaPrimitiveType.Int24,
        SchemaNumberType.UInt24 => SchemaPrimitiveType.UInt24,
        SchemaNumberType.Int32 => SchemaPrimitiveType.Int32,
        SchemaNumberType.UInt32 => SchemaPrimitiveType.UInt32,
        SchemaNumberType.Int64 => SchemaPrimitiveType.Int64,
        SchemaNumberType.UInt64 => SchemaPrimitiveType.UInt64,
        SchemaNumberType.ULeb128 => SchemaPrimitiveType.ULeb128,
        SchemaNumberType.SLeb128 => SchemaPrimitiveType.SLeb128,
        SchemaNumberType.Vlq => SchemaPrimitiveType.Vlq,
        SchemaNumberType.Half => SchemaPrimitiveType.Half,
        SchemaNumberType.Single => SchemaPrimitiveType.Single,
        SchemaNumberType.Double => SchemaPrimitiveType.Double,
        SchemaNumberType.SNorm8 => SchemaPrimitiveType.SNorm8,
        SchemaNumberType.UNorm8 => SchemaPrimitiveType.UNorm8,
        SchemaNumberType.SNorm16 => SchemaPrimitiveType.SNorm16,
        SchemaNumberType.UNorm16 => SchemaPrimitiveType.UNorm16,
        SchemaNumberType.Undefined => SchemaPrimitiveType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };
}