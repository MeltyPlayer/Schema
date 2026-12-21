using System;

namespace schema.binary;

public static class SchemaTypeExtensions {
  public static string GetTypeName(this NumberType type)
    => SchemaTypeSpec.Get(type).CSharpType!;

  public static string GetTypeName(this IntegerType type)
    => SchemaTypeSpec.Get(type).CSharpType!;

  public static string GetIntLabel(this IntegerType type)
    => SchemaTypeSpec.Get(type).MethodLabel;

  public static string GetEndiannessName(this Endianness type)
    => type switch {
        Endianness.BigEndian => "Endianness.BigEndian",
        Endianness.LittleEndian => "Endianness.LittleEndian",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}