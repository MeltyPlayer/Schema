using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class PointerToElementsAttribute
    : Attribute, IPointerToElementsAttribute {
  public PointerToElementsAttribute(SchemaIntegerType pointerType) {
    this.PointerType = pointerType;
  }

  public PointerToElementsAttribute(SchemaIntegerType pointerType,
                                    long nullValue) {
    this.PointerType = pointerType;
    this.NullValue = nullValue;
  }

  public SchemaIntegerType PointerType { get; }
  public long? NullValue { get; }
}

