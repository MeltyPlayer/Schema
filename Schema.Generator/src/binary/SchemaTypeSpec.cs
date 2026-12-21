using System;
using System.Collections.Generic;


namespace schema.binary;

internal readonly record struct SchemaTypeSpec(
    SchemaPrimitiveType PrimitiveType,
    NumberType NumberType,
    IntegerType IntegerType,
    string MethodLabel,
    string? CSharpType,
    int? ByteSize,
    bool IsSigned,
    bool IsInteger,
    bool IsFloat,
    bool IsNormalized) {
  private static readonly IReadOnlyDictionary<SchemaPrimitiveType, SchemaTypeSpec>
      BY_PRIMITIVE_ = new Dictionary<SchemaPrimitiveType, SchemaTypeSpec> {
          [SchemaPrimitiveType.Char] = new(
              SchemaPrimitiveType.Char,
              NumberType.Undefined,
              IntegerType.Undefined,
              "Char",
              "char",
              1,
              IsSigned: false,
              IsInteger: false,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.SByte] = new(
              SchemaPrimitiveType.SByte,
              NumberType.SByte,
              IntegerType.SByte,
              "SByte",
              "sbyte",
              1,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Byte] = new(
              SchemaPrimitiveType.Byte,
              NumberType.Byte,
              IntegerType.Byte,
              "Byte",
              "byte",
              1,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int16] = new(
              SchemaPrimitiveType.Int16,
              NumberType.Int16,
              IntegerType.Int16,
              "Int16",
              "short",
              2,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt16] = new(
              SchemaPrimitiveType.UInt16,
              NumberType.UInt16,
              IntegerType.UInt16,
              "UInt16",
              "ushort",
              2,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int24] = new(
              SchemaPrimitiveType.Int24,
              NumberType.Int24,
              IntegerType.Int24,
              "Int24",
              "int",
              3,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt24] = new(
              SchemaPrimitiveType.UInt24,
              NumberType.UInt24,
              IntegerType.UInt24,
              "UInt24",
              "uint",
              3,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int32] = new(
              SchemaPrimitiveType.Int32,
              NumberType.Int32,
              IntegerType.Int32,
              "Int32",
              "int",
              4,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt32] = new(
              SchemaPrimitiveType.UInt32,
              NumberType.UInt32,
              IntegerType.UInt32,
              "UInt32",
              "uint",
              4,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int64] = new(
              SchemaPrimitiveType.Int64,
              NumberType.Int64,
              IntegerType.Int64,
              "Int64",
              "long",
              8,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt64] = new(
              SchemaPrimitiveType.UInt64,
              NumberType.UInt64,
              IntegerType.UInt64,
              "UInt64",
              "ulong",
              8,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.ULeb128] = new(
              SchemaPrimitiveType.ULeb128,
              NumberType.ULeb128,
              IntegerType.ULeb128,
              "ULeb128",
              "ulong",
              null,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.SLeb128] = new(
              SchemaPrimitiveType.SLeb128,
              NumberType.SLeb128,
              IntegerType.SLeb128,
              "SLeb128",
              "long",
              null,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Vlq] = new(
              SchemaPrimitiveType.Vlq,
              NumberType.Vlq,
              IntegerType.Vlq,
              "Vlq",
              "ulong",
              null,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.ZigZag32] = new(
              SchemaPrimitiveType.ZigZag32,
              NumberType.ZigZag32,
              IntegerType.ZigZag32,
              "ZigZag32",
              "int",
              null,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.ZigZag64] = new(
              SchemaPrimitiveType.ZigZag64,
              NumberType.ZigZag64,
              IntegerType.ZigZag64,
              "ZigZag64",
              "long",
              null,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int128] = new(
              SchemaPrimitiveType.Int128,
              NumberType.Undefined,
              IntegerType.Undefined,
              "Int128",
              "System.Int128",
              16,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt128] = new(
              SchemaPrimitiveType.UInt128,
              NumberType.Undefined,
              IntegerType.Undefined,
              "UInt128",
              "System.UInt128",
              16,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.SystemHalf] = new(
              SchemaPrimitiveType.SystemHalf,
              NumberType.Half,
              IntegerType.Undefined,
              "SystemHalf",
              "System.Half",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Half] = new(
              SchemaPrimitiveType.Half,
              NumberType.Half,
              IntegerType.Undefined,
              "Half",
              "float",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Single] = new(
              SchemaPrimitiveType.Single,
              NumberType.Single,
              IntegerType.Undefined,
              "Single",
              "float",
              4,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Double] = new(
              SchemaPrimitiveType.Double,
              NumberType.Double,
              IntegerType.Undefined,
              "Double",
              "double",
              8,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Decimal] = new(
              SchemaPrimitiveType.Decimal,
              NumberType.Undefined,
              IntegerType.Undefined,
              "Decimal",
              "decimal",
              16,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.SNorm8] = new(
              SchemaPrimitiveType.SNorm8,
              NumberType.SNorm8,
              IntegerType.Undefined,
              "SNorm8",
              "float",
              1,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.UNorm8] = new(
              SchemaPrimitiveType.UNorm8,
              NumberType.UNorm8,
              IntegerType.Undefined,
              "UNorm8",
              "float",
              1,
              IsSigned: false,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.SNorm16] = new(
              SchemaPrimitiveType.SNorm16,
              NumberType.SNorm16,
              IntegerType.Undefined,
              "SNorm16",
              "float",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.UNorm16] = new(
              SchemaPrimitiveType.UNorm16,
              NumberType.UNorm16,
              IntegerType.Undefined,
              "UNorm16",
              "float",
              2,
              IsSigned: false,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
      };

  public static bool TryGet(
      SchemaPrimitiveType primitiveType,
      out SchemaTypeSpec spec)
    => BY_PRIMITIVE_.TryGetValue(primitiveType, out spec);

  public static SchemaTypeSpec Get(SchemaPrimitiveType primitiveType)
    => TryGet(primitiveType, out var spec)
        ? spec
        : throw new ArgumentOutOfRangeException(
            nameof(primitiveType),
            primitiveType,
            null);

  public static SchemaTypeSpec Get(NumberType numberType) {
    var primitiveType = numberType.AsPrimitiveType();
    return TryGet(primitiveType, out var spec) && spec.NumberType != NumberType.Undefined
        ? spec
        : throw new ArgumentOutOfRangeException(
            nameof(numberType),
            numberType,
            null);
  }

  public static bool TryGetSize(IntegerType integerType, out int size) {
    var primitiveType = integerType.AsPrimitiveType();
    if (TryGet(primitiveType, out var spec) && spec.IsInteger && spec.ByteSize is { } byteSize) {
      size = byteSize;
      return true;
    }

    size = default;
    return false;
  }

  public static SchemaTypeSpec Get(IntegerType integerType) {
    var primitiveType = integerType.AsPrimitiveType();
    return TryGet(primitiveType, out var spec) && spec.IsInteger
        ? spec
        : throw new ArgumentOutOfRangeException(
            nameof(integerType),
            integerType,
            null);
  }

  public static (string Name, int ByteSize) GetKnownStruct(
      KnownStruct knownStruct)
    => knownStruct switch {
        KnownStruct.VECTOR2    => ("Vector2", 2 * 4),
        KnownStruct.VECTOR3    => ("Vector3", 3 * 4),
        KnownStruct.VECTOR4    => ("Vector4", 4 * 4),
        KnownStruct.MATRIX4X4  => ("Matrix4x4", 4 * 4 * 4),
        KnownStruct.MATRIX3X2  => ("Matrix3x2", 3 * 2 * 4),
        KnownStruct.QUATERNION => ("Quaternion", 4 * 4),
        KnownStruct.GUID       => ("Guid", 16),
        _ => throw new ArgumentOutOfRangeException(
            nameof(knownStruct),
            knownStruct,
            null)
    };

  public static bool TryGetKnownStructComponentCount(
      KnownStruct knownStruct,
      out int componentCount) {
    switch (knownStruct) {
      case KnownStruct.VECTOR2:
        componentCount = 2;
        return true;
      case KnownStruct.VECTOR3:
        componentCount = 3;
        return true;
      case KnownStruct.VECTOR4:
      case KnownStruct.QUATERNION:
        componentCount = 4;
        return true;
      default:
        componentCount = 0;
        return false;
    }
  }
}

internal static class BinarySchemaConstants {
  public const string SCHEMA_SIZE_NAME = "SCHEMA_SIZE";
}

