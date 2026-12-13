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
          [SchemaPrimitiveType.Char] = new(
              SchemaPrimitiveType.Char,
              SchemaNumberType.Undefined,
              SchemaIntegerType.Undefined,
              "Char",
              "char",
              1,
              IsSigned: false,
              IsInteger: false,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.SByte] = new(
              SchemaPrimitiveType.SByte,
              SchemaNumberType.SByte,
              SchemaIntegerType.SByte,
              "SByte",
              "sbyte",
              1,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Byte] = new(
              SchemaPrimitiveType.Byte,
              SchemaNumberType.Byte,
              SchemaIntegerType.Byte,
              "Byte",
              "byte",
              1,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int16] = new(
              SchemaPrimitiveType.Int16,
              SchemaNumberType.Int16,
              SchemaIntegerType.Int16,
              "Int16",
              "short",
              2,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt16] = new(
              SchemaPrimitiveType.UInt16,
              SchemaNumberType.UInt16,
              SchemaIntegerType.UInt16,
              "UInt16",
              "ushort",
              2,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int24] = new(
              SchemaPrimitiveType.Int24,
              SchemaNumberType.Int24,
              SchemaIntegerType.Int24,
              "Int24",
              "int",
              3,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt24] = new(
              SchemaPrimitiveType.UInt24,
              SchemaNumberType.UInt24,
              SchemaIntegerType.UInt24,
              "UInt24",
              "uint",
              3,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int32] = new(
              SchemaPrimitiveType.Int32,
              SchemaNumberType.Int32,
              SchemaIntegerType.Int32,
              "Int32",
              "int",
              4,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt32] = new(
              SchemaPrimitiveType.UInt32,
              SchemaNumberType.UInt32,
              SchemaIntegerType.UInt32,
              "UInt32",
              "uint",
              4,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int64] = new(
              SchemaPrimitiveType.Int64,
              SchemaNumberType.Int64,
              SchemaIntegerType.Int64,
              "Int64",
              "long",
              8,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt64] = new(
              SchemaPrimitiveType.UInt64,
              SchemaNumberType.UInt64,
              SchemaIntegerType.UInt64,
              "UInt64",
              "ulong",
              8,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.ULeb128] = new(
              SchemaPrimitiveType.ULeb128,
              SchemaNumberType.ULeb128,
              SchemaIntegerType.ULeb128,
              "ULeb128",
              "ulong",
              null,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.SLeb128] = new(
              SchemaPrimitiveType.SLeb128,
              SchemaNumberType.SLeb128,
              SchemaIntegerType.SLeb128,
              "SLeb128",
              "long",
              null,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Vlq] = new(
              SchemaPrimitiveType.Vlq,
              SchemaNumberType.Vlq,
              SchemaIntegerType.Vlq,
              "Vlq",
              "ulong",
              null,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.Int128] = new(
              SchemaPrimitiveType.Int128,
              SchemaNumberType.Undefined,
              SchemaIntegerType.Undefined,
              "Int128",
              "System.Int128",
              16,
              IsSigned: true,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.UInt128] = new(
              SchemaPrimitiveType.UInt128,
              SchemaNumberType.Undefined,
              SchemaIntegerType.Undefined,
              "UInt128",
              "System.UInt128",
              16,
              IsSigned: false,
              IsInteger: true,
              IsFloat: false,
              IsNormalized: false),
          [SchemaPrimitiveType.SystemHalf] = new(
              SchemaPrimitiveType.SystemHalf,
              SchemaNumberType.Half,
              SchemaIntegerType.Undefined,
              "SystemHalf",
              "System.Half",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Half] = new(
              SchemaPrimitiveType.Half,
              SchemaNumberType.Half,
              SchemaIntegerType.Undefined,
              "Half",
              "float",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Single] = new(
              SchemaPrimitiveType.Single,
              SchemaNumberType.Single,
              SchemaIntegerType.Undefined,
              "Single",
              "float",
              4,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Double] = new(
              SchemaPrimitiveType.Double,
              SchemaNumberType.Double,
              SchemaIntegerType.Undefined,
              "Double",
              "double",
              8,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.Decimal] = new(
              SchemaPrimitiveType.Decimal,
              SchemaNumberType.Undefined,
              SchemaIntegerType.Undefined,
              "Decimal",
              "decimal",
              16,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: false),
          [SchemaPrimitiveType.SNorm8] = new(
              SchemaPrimitiveType.SNorm8,
              SchemaNumberType.SNorm8,
              SchemaIntegerType.Undefined,
              "SNorm8",
              "float",
              1,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.UNorm8] = new(
              SchemaPrimitiveType.UNorm8,
              SchemaNumberType.UNorm8,
              SchemaIntegerType.Undefined,
              "UNorm8",
              "float",
              1,
              IsSigned: false,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.SNorm16] = new(
              SchemaPrimitiveType.SNorm16,
              SchemaNumberType.SNorm16,
              SchemaIntegerType.Undefined,
              "SNorm16",
              "float",
              2,
              IsSigned: true,
              IsInteger: false,
              IsFloat: true,
              IsNormalized: true),
          [SchemaPrimitiveType.UNorm16] = new(
              SchemaPrimitiveType.UNorm16,
              SchemaNumberType.UNorm16,
              SchemaIntegerType.Undefined,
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

  public static SchemaTypeSpec Get(SchemaNumberType numberType) {
    var primitiveType = numberType.AsPrimitiveType();
    return TryGet(primitiveType, out var spec) && spec.NumberType != SchemaNumberType.Undefined
        ? spec
        : throw new ArgumentOutOfRangeException(
            nameof(numberType),
            numberType,
            null);
  }

  public static bool TryGetSize(SchemaIntegerType integerType, out int size) {
    var primitiveType = integerType.AsPrimitiveType();
    if (TryGet(primitiveType, out var spec) && spec.IsInteger && spec.ByteSize is { } byteSize) {
      size = byteSize;
      return true;
    }

    size = default;
    return false;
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

