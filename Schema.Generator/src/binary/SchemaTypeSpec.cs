using System;
using System.Collections.Generic;


namespace schema.binary;

internal readonly record struct SchemaTypeSpec(
    SchemaPrimitiveType PrimitiveType,
    SchemaNumberType NumberType,
    SchemaIntegerType IntegerType,
    string MethodLabel,
    string? CSharpType,
    int? ByteSize,
    bool IsSigned,
    bool IsInteger,
    bool IsFloat,
    bool IsNormalized) {
  private static readonly IReadOnlyDictionary<SchemaPrimitiveType, SchemaTypeSpec>
      BY_PRIMITIVE_ = new Dictionary<SchemaPrimitiveType, SchemaTypeSpec> {
          [SchemaPrimitiveType.CHAR] = new(
              SchemaPrimitiveType.CHAR,
              SchemaNumberType.UNDEFINED,
              SchemaIntegerType.UNDEFINED,
              "Char",
              "char",
              1,
              IsSigned: false,
              IsInteger: false,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.SBYTE] = new(
              SchemaPrimitiveType.SBYTE,
              SchemaNumberType.SBYTE,
              SchemaIntegerType.SBYTE,
              "SByte",
              "sbyte",
              1,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.BYTE] = new(
              SchemaPrimitiveType.BYTE,
              SchemaNumberType.BYTE,
              SchemaIntegerType.BYTE,
              "Byte",
              "byte",
              1,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.INT16] = new(
              SchemaPrimitiveType.INT16,
              SchemaNumberType.INT16,
              SchemaIntegerType.INT16,
              "Int16",
              "short",
              2,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UINT16] = new(
              SchemaPrimitiveType.UINT16,
              SchemaNumberType.UINT16,
              SchemaIntegerType.UINT16,
              "UInt16",
              "ushort",
              2,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.INT24] = new(
              SchemaPrimitiveType.INT24,
              SchemaNumberType.INT24,
              SchemaIntegerType.INT24,
              "Int24",
              "int",
              3,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UINT24] = new(
              SchemaPrimitiveType.UINT24,
              SchemaNumberType.UINT24,
              SchemaIntegerType.UINT24,
              "UInt24",
              "uint",
              3,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.INT32] = new(
              SchemaPrimitiveType.INT32,
              SchemaNumberType.INT32,
              SchemaIntegerType.INT32,
              "Int32",
              "int",
              4,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UINT32] = new(
              SchemaPrimitiveType.UINT32,
              SchemaNumberType.UINT32,
              SchemaIntegerType.UINT32,
              "UInt32",
              "uint",
              4,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.INT64] = new(
              SchemaPrimitiveType.INT64,
              SchemaNumberType.INT64,
              SchemaIntegerType.INT64,
              "Int64",
              "long",
              8,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UINT64] = new(
              SchemaPrimitiveType.UINT64,
              SchemaNumberType.UINT64,
              SchemaIntegerType.UINT64,
              "UInt64",
              "ulong",
              8,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.HALF] = new(
              SchemaPrimitiveType.HALF,
              SchemaNumberType.HALF,
              SchemaIntegerType.UNDEFINED,
              "Half",
              "float",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.SINGLE] = new(
              SchemaPrimitiveType.SINGLE,
              SchemaNumberType.SINGLE,
              SchemaIntegerType.UNDEFINED,
              "Single",
              "float",
              4,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.DOUBLE] = new(
              SchemaPrimitiveType.DOUBLE,
              SchemaNumberType.DOUBLE,
              SchemaIntegerType.UNDEFINED,
              "Double",
              "double",
              8,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.SN8] = new(
              SchemaPrimitiveType.SN8,
              SchemaNumberType.SN8,
              SchemaIntegerType.UNDEFINED,
              "Sn8",
              "float",
              1,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.UN8] = new(
              SchemaPrimitiveType.UN8,
              SchemaNumberType.UN8,
              SchemaIntegerType.UNDEFINED,
              "Un8",
              "float",
              1,
              IsSigned: false,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.SN16] = new(
              SchemaPrimitiveType.SN16,
              SchemaNumberType.SN16,
              SchemaIntegerType.UNDEFINED,
              "Sn16",
              "float",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.UN16] = new(
              SchemaPrimitiveType.UN16,
              SchemaNumberType.UN16,
              SchemaIntegerType.UNDEFINED,
              "Un16",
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

  public static SchemaTypeSpec Get(SchemaNumberType numberType) {
    var primitiveType = numberType.AsPrimitiveType();
    return TryGet(primitiveType, out var spec) && spec.NumberType != SchemaNumberType.UNDEFINED
        ? spec
        : throw new ArgumentOutOfRangeException(
            nameof(numberType),
            numberType,
            null);
  }

  public static SchemaTypeSpec Get(SchemaIntegerType integerType) {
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
        _ => throw new ArgumentOutOfRangeException(
            nameof(knownStruct),
            knownStruct,
            null)
    };
}

