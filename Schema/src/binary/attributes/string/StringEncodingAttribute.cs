using System;



namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class StringEncodingAttribute : Attribute {
  public StringEncodingAttribute(StringEncodingType encodingType) {
    this.EncodingType = encodingType;
  }

  public StringEncodingType EncodingType { get; }
}
