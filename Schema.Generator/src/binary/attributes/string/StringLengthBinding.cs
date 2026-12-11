namespace schema.binary.attributes;

public interface IStringLengthAttribute {
  StringLengthType Method { get; }
  SchemaIntegerType ImmediateLengthType { get; }
  IMemberReference? OtherMember { get; }
  int ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="StringLengthAttribute"/> and
///   <see cref="RStringLengthAttribute"/>.
/// </summary>
public sealed record BoundStringLength(
    StringLengthType Method,
    SchemaIntegerType ImmediateLengthType,
    IMemberReference? OtherMember,
    int ConstLength) : IStringLengthAttribute;

