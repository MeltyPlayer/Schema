namespace schema.binary.attributes;

public interface IStringLengthAttribute {
  StringCountType Method { get; }
  IntegerType ImmediateLengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="CharCountAttribute"/> and
///   <see cref="RCharCountAttribute"/>.
/// </summary>
public sealed record BoundStringLength(
    StringCountType Method,
    IntegerType ImmediateLengthType,
    IMemberReference? OtherMember,
    uint ConstLength) : IStringLengthAttribute;

