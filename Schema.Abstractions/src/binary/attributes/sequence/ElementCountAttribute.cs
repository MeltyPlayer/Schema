using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class ElementCountAttribute : Attribute {
  /// <summary>
  ///   Parses an integer length with the given format immediately before the array.
  /// </summary>
  public ElementCountAttribute(SchemaIntegerType lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = lengthType;
  }

  /// <summary>
  ///   Uses a constant integer for the length.
  /// </summary>
  public ElementCountAttribute(uint constLength) {
    this.Method = SequenceCountType.ConstLength;
    this.ConstLength = constLength;
  }

  public SequenceCountType Method { get; }

  public SchemaIntegerType LengthType { get; }
  public uint ConstLength { get; }
}

