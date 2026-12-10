using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class SequenceLengthAttribute : Attribute {
  /// <summary>
  ///   Parses an integer length with the given format immediately before the array.
  /// </summary>
  public SequenceLengthAttribute(SchemaIntegerType lengthType) {
    this.Method = SequenceLengthType.IMMEDIATE_VALUE;
    this.LengthType = lengthType;
  }

  /// <summary>
  ///   Uses a constant integer for the length.
  /// </summary>
  public SequenceLengthAttribute(uint constLength) {
    this.Method = SequenceLengthType.CONST_LENGTH;
    this.ConstLength = constLength;
  }

  public SequenceLengthType Method { get; }

  public SchemaIntegerType LengthType { get; }
  public uint ConstLength { get; }
}

