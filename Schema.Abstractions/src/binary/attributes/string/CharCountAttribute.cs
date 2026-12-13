using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class CharCountAttribute : Attribute {
  /// <summary>
  ///   Parses a length with the given format immediately before the string.
  /// </summary>
  public CharCountAttribute(SchemaIntegerType lengthType) {
    this.Method = StringCountType.ImmediateValue;
    this.ImmediateLengthType = lengthType;
  }

  public CharCountAttribute(uint constLength) {
    this.Method = StringCountType.Const;
    this.ConstLength = constLength;
  }

  public StringCountType Method { get; }

  public SchemaIntegerType ImmediateLengthType { get; }
  public uint ConstLength { get; }
}

