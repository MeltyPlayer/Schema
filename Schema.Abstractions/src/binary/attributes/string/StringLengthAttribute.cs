using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class StringLengthAttribute : Attribute {
  /// <summary>
  ///   Parses a length with the given format immediately before the string.
  /// </summary>
  public StringLengthAttribute(SchemaIntegerType lengthType) {
    this.Method = StringLengthType.ImmediateValue;
    this.ImmediateLengthType = lengthType;
  }

  public StringLengthAttribute(int constLength) {
    this.Method = StringLengthType.Const;
    this.ConstLength = constLength;
  }

  public StringLengthType Method { get; }

  public SchemaIntegerType ImmediateLengthType { get; }
  public int ConstLength { get; }
}

