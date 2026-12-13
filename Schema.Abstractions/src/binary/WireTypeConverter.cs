using System;


namespace schema.binary;

internal static class WireTypeConverter {
  public static bool TryToIntegerType(
      Type? type,
      out IntegerType integerType) {
    if (type == typeof(sbyte)) {
      integerType = IntegerType.SByte;
      return true;
    }

    if (type == typeof(byte)) {
      integerType = IntegerType.Byte;
      return true;
    }

    if (type == typeof(short)) {
      integerType = IntegerType.Int16;
      return true;
    }

    if (type == typeof(ushort)) {
      integerType = IntegerType.UInt16;
      return true;
    }

    if (type == typeof(int)) {
      integerType = IntegerType.Int32;
      return true;
    }

    if (type == typeof(uint)) {
      integerType = IntegerType.UInt32;
      return true;
    }

    if (type == typeof(long)) {
      integerType = IntegerType.Int64;
      return true;
    }

    if (type == typeof(ulong)) {
      integerType = IntegerType.UInt64;
      return true;
    }

    integerType = IntegerType.Undefined;
    return false;
  }

  public static bool TryToNumberType(
      Type? type,
      out NumberType numberType) {
    if (TryToIntegerType(type, out var integerType)) {
      numberType = integerType.AsNumberType();
      return true;
    }

    if (type == typeof(float)) {
      numberType = NumberType.Single;
      return true;
    }

    if (type == typeof(double)) {
      numberType = NumberType.Double;
      return true;
    }

    if (type?.FullName == "System.Half") {
      numberType = NumberType.Half;
      return true;
    }

    numberType = NumberType.Undefined;
    return false;
  }

  public static IntegerType ToIntegerTypeOrUndefined(Type? type)
    => TryToIntegerType(type, out var integerType)
        ? integerType
        : IntegerType.Undefined;

  public static NumberType ToNumberTypeOrUndefined(Type? type)
    => TryToNumberType(type, out var numberType)
        ? numberType
        : NumberType.Undefined;
}

