using System;

namespace schema.binary.attributes;

[AttributeUsage(
    AttributeTargets.Class |
    AttributeTargets.Struct |
    AttributeTargets.Field |
    AttributeTargets.Property,
    AllowMultiple = true)]
public sealed class ProvideAttribute(Type? exportedType = null) : Attribute {
  public Type? ExportedType { get; } = exportedType;
}

