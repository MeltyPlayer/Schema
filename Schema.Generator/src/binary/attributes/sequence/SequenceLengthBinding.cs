namespace schema.binary.attributes;

public interface ISequenceLengthAttribute {
  SequenceLengthType Method { get; }
  SchemaIntegerType LengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
  bool IsByteLength { get; }
}

/// <summary>
///   Bound form of <see cref="ElementCountAttribute"/>,
///   <see cref="RElementCountAttribute"/>, <see cref="ByteLengthAttribute"/>,
///   and <see cref="RByteLengthAttribute"/>.
/// </summary>
public sealed record BoundSequenceLength(
    SequenceLengthType Method,
    SchemaIntegerType LengthType,
    IMemberReference? OtherMember,
    uint ConstLength,
    bool IsByteLength = false) : ISequenceLengthAttribute;

