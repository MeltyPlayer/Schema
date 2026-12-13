using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class ElementCountAttribute : Attribute {
  /// <summary>
  ///   Parses an integer length with the given format immediately before the array.
  /// </summary>
  public ElementCountAttribute(IntegerType lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = lengthType;
  }

  /// <summary>
  ///   Parses an integer length with the given CLR type immediately before the array.
  /// </summary>
  public ElementCountAttribute(Type lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = WireTypeConverter.ToIntegerTypeOrUndefined(lengthType);
  }

  /// <summary>
  ///   Uses a constant integer for the length.
  /// </summary>
  public ElementCountAttribute(uint constLength) {
    this.Method = SequenceCountType.ConstLength;
    this.ConstLength = constLength;
  }

  public SequenceCountType Method { get; }

  public IntegerType LengthType { get; }
  public uint ConstLength { get; }
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ElementCountAttribute<T>()
    : ElementCountAttribute(typeof(T));
#endif

