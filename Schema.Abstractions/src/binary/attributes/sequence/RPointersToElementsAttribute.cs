using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsAttribute
    : Attribute, IPointersToElementsAttribute {
  public RPointersToElementsAttribute(SchemaIntegerType pointerType) {
    this.PointerType = pointerType;
  }

  public RPointersToElementsAttribute(SchemaIntegerType pointerType,
                                      long nullValue) {
    this.PointerType = pointerType;
    this.NullValue = nullValue;
  }

  public SchemaIntegerType PointerType { get; }
  public long? NullValue { get; }
}

