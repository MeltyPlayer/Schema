using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class ByteLengthAttribute : Attribute {
  /// <summary>
  ///   Parses an integer byte length with the given format immediately before the sequence.
  /// </summary>
  public ByteLengthAttribute(SchemaIntegerType lengthType) {
    this.Method = SequenceLengthType.ImmediateValue;
    this.LengthType = lengthType;
  }

  /// <summary>
  ///   Uses a constant byte length for the sequence.
  /// </summary>
  public ByteLengthAttribute(uint constByteLength) {
    this.Method = SequenceLengthType.ConstLength;
    this.ConstByteLength = constByteLength;
  }

  public SequenceLengthType Method { get; }
  public SchemaIntegerType LengthType { get; }
  public uint ConstByteLength { get; }
}

