using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class PointersToElementsAttribute
    : Attribute, IPointersToElementsAttribute {
  public PointersToElementsAttribute(SchemaIntegerType pointerType) {
    this.PointerType = pointerType;
  }

  public PointersToElementsAttribute(SchemaIntegerType pointerType,
                                     long nullValue) {
    this.PointerType = pointerType;
    this.NullValue = nullValue;
  }

  public SchemaIntegerType PointerType { get; }
  public long? NullValue { get; }
}

