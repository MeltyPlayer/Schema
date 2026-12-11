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
  string? IPointersToElementsAttribute.BaseQueue => null;
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
}

