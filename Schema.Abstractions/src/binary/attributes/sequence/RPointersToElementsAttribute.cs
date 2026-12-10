using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsAttribute(
    SchemaIntegerType pointerType)
    : Attribute, IPointersToElementsAttribute {
  public SchemaIntegerType PointerType { get; } = pointerType;
  public long? NullValue => null;
}
