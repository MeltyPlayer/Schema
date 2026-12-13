using System;


namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a string whose length is measured in characters (fixed length or prefixed by an immediate count).
/// </summary>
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
/// <inheritdoc cref="CharCountAttribute"/>
/// <typeparam name="T">Integer type used to store the character count.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class CharCountAttribute<T>()
    : CharCountAttribute(typeof(T));
#endif

