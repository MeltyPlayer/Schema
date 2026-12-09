using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointerToElementsAttribute
    : Attribute, IPointerToElementsAttribute {
  public RPointerToElementsAttribute(SchemaIntegerType pointerType) {
    this.PointerType = pointerType;
  }

  public RPointerToElementsAttribute(SchemaIntegerType pointerType,
                                     long nullValue) {
    this.PointerType = pointerType;
    this.NullValue = nullValue;
  }

  public SchemaIntegerType PointerType { get; }
  public long? NullValue { get; }
}

