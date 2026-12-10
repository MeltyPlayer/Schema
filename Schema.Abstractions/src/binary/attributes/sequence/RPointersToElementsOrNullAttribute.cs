using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsOrNullAttribute(
    SchemaIntegerType pointerType,
    long nullValue = 0)
    : Attribute, IPointersToElementsAttribute {
  public SchemaIntegerType PointerType { get; } = pointerType;
  public long? NullValue { get; } = nullValue;
  public string? Base { get; set; }
  string? IPointersToElementsAttribute.BaseSection => null;
  public bool SelfRelative { get; set; }
}

