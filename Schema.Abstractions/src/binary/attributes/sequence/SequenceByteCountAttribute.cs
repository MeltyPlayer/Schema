using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class SequenceByteCountAttribute : Attribute {
  /// <summary>
  ///   Parses an integer byte length with the given format immediately before the sequence.
  /// </summary>
  public SequenceByteCountAttribute(IntegerType lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = lengthType;
  }

  /// <summary>
  ///   Parses an integer byte length with the given CLR type immediately before the sequence.
  /// </summary>
  public SequenceByteCountAttribute(Type lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = WireTypeConverter.ToIntegerTypeOrUndefined(lengthType);
  }

  /// <summary>
  ///   Uses a constant byte length for the sequence.
  /// </summary>
  public SequenceByteCountAttribute(uint constByteCount) {
    this.Method = SequenceCountType.ConstLength;
    this.ConstByteCount = constByteCount;
  }

  public SequenceCountType Method { get; }
  public IntegerType LengthType { get; }
  public uint ConstByteCount { get; }
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SequenceByteCountAttribute<T>()
    : SequenceByteCountAttribute(typeof(T));
#endif

