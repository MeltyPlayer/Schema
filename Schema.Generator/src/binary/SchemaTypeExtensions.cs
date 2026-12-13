using schema.binary.text;


namespace schema.binary;

public static class SchemaTypeExtensions {
  public static string GetTypeName(this NumberType type)
    => SchemaGeneratorUtil.GetTypeName(type);

  public static string GetTypeName(this IntegerType type)
    => SchemaGeneratorUtil.GetTypeName(type.AsNumberType());

  public static string GetIntLabel(this IntegerType type)
    => SchemaGeneratorUtil.GetIntLabel(type);
}