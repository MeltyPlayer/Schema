namespace schema.binary.attributes;

public interface IStringLengthAttribute {
  StringCountType Method { get; }
  SchemaIntegerType ImmediateLengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="CharCountAttribute"/> and
///   <see cref="RCharCountAttribute"/>.
/// </summary>
public sealed record BoundStringLength(
    StringCountType Method,
    SchemaIntegerType ImmediateLengthType,
    IMemberReference? OtherMember,
    uint ConstLength) : IStringLengthAttribute;

