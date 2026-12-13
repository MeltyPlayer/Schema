namespace schema.binary.attributes;

public interface IStringLengthAttribute {
  StringCountType Method { get; }
  IntegerType ImmediateLengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
  bool IsByteLength { get; }
  char PadChar { get; }
  bool TrimPadding { get; }
}

/// <summary>
///   Bound form of <see cref="CharCountAttribute"/>,
///   <see cref="RCharCountAttribute"/>, <see cref="StringByteCountAttribute"/>,
///   and <see cref="RStringByteCountAttribute"/>.
/// </summary>
public sealed record BoundStringLength(
    StringCountType Method,
    IntegerType ImmediateLengthType,
    IMemberReference? OtherMember,
    uint ConstLength,
    bool IsByteLength = false,
    char PadChar = '\0',
    bool TrimPadding = true) : IStringLengthAttribute;

