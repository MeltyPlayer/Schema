using System;

using schema.binary;


namespace schema.binary.attributes;

/// <summary>
/// Overrides the character encoding used to read and write a string or <see langword="char"/> member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class StringEncodingAttribute : Attribute {
  public StringEncodingAttribute(TextEncoding encodingType) {
    this.EncodingType = encodingType;
  }

  public TextEncoding EncodingType { get; }
}
