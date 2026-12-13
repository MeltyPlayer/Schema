using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class SequenceByteCountAttribute : Attribute {
  /// <summary>
  ///   Parses an integer byte length with the given format immediately before the sequence.
  /// </summary>
  public SequenceByteCountAttribute(SchemaIntegerType lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = lengthType;
  }

  /// <summary>
  ///   Uses a constant byte length for the sequence.
  /// </summary>
  public SequenceByteCountAttribute(uint constByteCount) {
    this.Method = SequenceCountType.ConstLength;
    this.ConstByteCount = constByteCount;
  }

  public SequenceCountType Method { get; }
  public SchemaIntegerType LengthType { get; }
  public uint ConstByteCount { get; }
}

