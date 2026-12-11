namespace schema.binary.attributes;

public interface ISequenceLengthAttribute {
  SequenceLengthType Method { get; }
  SchemaIntegerType LengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="ElementCountAttribute"/> and
///   <see cref="RElementCountAttribute"/>.
/// </summary>
public sealed record BoundSequenceLength(
    SequenceLengthType Method,
    SchemaIntegerType LengthType,
    IMemberReference? OtherMember,
    uint ConstLength) : ISequenceLengthAttribute;

