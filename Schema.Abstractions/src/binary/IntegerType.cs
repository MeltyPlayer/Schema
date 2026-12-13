using System;


namespace schema.binary;

/// <summary>
///   Specifies the binary wire integer representation used for a schema field or length prefix.
/// </summary>
public enum IntegerType {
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
  Vlq,
  ZigZag32,
  ZigZag64
}

public static class IntegerTypeExtensions {
  public static NumberType AsNumberType(this IntegerType type)
    => type switch {
        IntegerType.SByte => NumberType.SByte,
        IntegerType.Byte => NumberType.Byte,
        IntegerType.Int16 => NumberType.Int16,
        IntegerType.UInt16 => NumberType.UInt16,
        IntegerType.Int24 => NumberType.Int24,
        IntegerType.UInt24 => NumberType.UInt24,
        IntegerType.Int32 => NumberType.Int32,
        IntegerType.UInt32 => NumberType.UInt32,
        IntegerType.Int64 => NumberType.Int64,
        IntegerType.UInt64 => NumberType.UInt64,
        IntegerType.ULeb128 => NumberType.ULeb128,
        IntegerType.SLeb128 => NumberType.SLeb128,
        IntegerType.Vlq => NumberType.Vlq,
        IntegerType.ZigZag32 => NumberType.ZigZag32,
        IntegerType.ZigZag64 => NumberType.ZigZag64,
        IntegerType.Undefined => NumberType.Undefined,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

  public static SchemaPrimitiveType AsPrimitiveType(
      this IntegerType type)
    => type.AsNumberType().AsPrimitiveType();

  public static bool CanAcceptAnInt32(this IntegerType type)
    => type switch {
        IntegerType.Byte   => false,
        IntegerType.SByte  => false,
        IntegerType.Int16  => false,
        IntegerType.UInt16 => false,
        IntegerType.Int24  => false,
        IntegerType.UInt24 => false,
        IntegerType.Int32  => true,
        IntegerType.UInt32 => false,
        IntegerType.Int64  => true,
        IntegerType.UInt64 => false,
        IntegerType.SLeb128 => true,
        IntegerType.ULeb128 => false,
        IntegerType.Vlq    => false,
        IntegerType.ZigZag32 => true,
        IntegerType.ZigZag64 => true,
        _                        => false,
    };

  public static bool CanBeStoredInAnInt32(this IntegerType type)
    => type switch {
        IntegerType.Byte   => true,
        IntegerType.SByte  => true,
        IntegerType.Int16  => true,
        IntegerType.UInt16 => true,
        IntegerType.Int24  => true,
        IntegerType.UInt24 => true,
        IntegerType.Int32  => true,
        IntegerType.ZigZag32 => true,
        IntegerType.UInt32 => false,
        IntegerType.Int64  => false,
        IntegerType.UInt64 => false,
        _                        => false,
    };
}