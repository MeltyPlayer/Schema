using System;

using schema.binary;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class StringEncodingAttribute : Attribute {
  public StringEncodingAttribute(TextEncoding encodingType) {
    this.EncodingType = encodingType;
  }

  public TextEncoding EncodingType { get; }
}
