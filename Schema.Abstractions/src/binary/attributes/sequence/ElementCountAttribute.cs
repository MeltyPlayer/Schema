using System;


namespace schema.binary.attributes;

/// <summary>
/// Prefixes a sequence with an element count when reading and writing.
/// </summary>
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

  /// <summary>
  ///   Parses an immediate integer length whose wire width comes from
  ///   <paramref name="widthMemberName"/> (which must have type <see cref="IntegerType"/>).
  /// </summary>
  public ElementCountAttribute(string widthMemberName) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = IntegerType.Undefined;
    this.WidthMemberName = widthMemberName;
  }

  public SequenceCountType Method { get; }

  public IntegerType LengthType { get; }
  public uint ConstLength { get; }
  public string? WidthMemberName { get; }
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="ElementCountAttribute"/>
/// <typeparam name="T">Integer type used to store the element count.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ElementCountAttribute<T>()
    : ElementCountAttribute(typeof(T));
#endif

