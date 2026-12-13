using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class CharCountAttribute : Attribute {
  /// <summary>
  ///   Parses a length with the given format immediately before the string.
  /// </summary>
  public CharCountAttribute(IntegerType lengthType) {
    this.Method = StringCountType.ImmediateValue;
    this.ImmediateLengthType = lengthType;
  }

  /// <summary>
  ///   Parses a length with the given CLR type immediately before the string.
  /// </summary>
  public CharCountAttribute(Type lengthType) {
    this.Method = StringCountType.ImmediateValue;
    this.ImmediateLengthType =
        WireTypeConverter.ToIntegerTypeOrUndefined(lengthType);
  }

  public CharCountAttribute(uint constLength) {
    this.Method = StringCountType.Const;
    this.ConstLength = constLength;
  }

  public StringCountType Method { get; }

  public IntegerType ImmediateLengthType { get; }
  public uint ConstLength { get; }

  public char PadChar { get; set; } = '\0';
  public bool TrimPadding { get; set; } = true;
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class CharCountAttribute<T>()
    : CharCountAttribute(typeof(T));
#endif

