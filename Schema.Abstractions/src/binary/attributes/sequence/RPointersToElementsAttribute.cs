using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsAttribute(
    SchemaIntegerType pointerType)
    : Attribute, IPointersToElementsAttribute {
  public SchemaIntegerType PointerType { get; } = pointerType;
  public long? NullValue => null;
  public string? Base { get; set; }
  string? IPointersToElementsAttribute.BaseQueue => null;
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
}
