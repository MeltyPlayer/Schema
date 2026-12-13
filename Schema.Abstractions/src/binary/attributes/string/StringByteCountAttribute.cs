using System;


namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a string whose length is measured in bytes (fixed buffer or prefixed by an immediate byte count).
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class StringByteCountAttribute : Attribute {
  /// <summary>
  ///   Parses a byte count with the given format immediately before the string.
  /// </summary>
  public StringByteCountAttribute(IntegerType lengthType) {
    this.Method = StringCountType.ImmediateValue;
    this.ImmediateLengthType = lengthType;
  }

  /// <summary>
  ///   Parses a byte count with the given CLR type immediately before the string.
  /// </summary>
  public StringByteCountAttribute(Type lengthType) {
    this.Method = StringCountType.ImmediateValue;
    this.ImmediateLengthType =
        WireTypeConverter.ToIntegerTypeOrUndefined(lengthType);
  }

  /// <summary>
  ///   Reads/writes a fixed byte buffer of <paramref name="constByteCount"/> bytes.
  /// </summary>
  public StringByteCountAttribute(uint constByteCount) {
    this.Method = StringCountType.Const;
    this.ConstByteCount = constByteCount;
  }

  public StringCountType Method { get; }

  public IntegerType ImmediateLengthType { get; }
  public uint ConstByteCount { get; }

  public char PadChar { get; set; } = '\0';
  public bool TrimPadding { get; set; } = true;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="StringByteCountAttribute"/>
/// <typeparam name="T">Integer type used to store the byte count.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class StringByteCountAttribute<T>()
    : StringByteCountAttribute(typeof(T));
#endif

