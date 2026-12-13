namespace schema.binary.attributes;

public interface ISequenceLengthAttribute {
  SequenceCountType Method { get; }
  SchemaIntegerType LengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
  bool IsByteLength { get; }
}

/// <summary>
///   Bound form of <see cref="ElementCountAttribute"/>,
///   <see cref="RElementCountAttribute"/>, <see cref="SequenceByteCountAttribute"/>,
///   and <see cref="RSequenceByteCountAttribute"/>.
/// </summary>
public sealed record BoundSequenceLength(
    SequenceCountType Method,
    SchemaIntegerType LengthType,
    IMemberReference? OtherMember,
    uint ConstLength,
    bool IsByteLength = false) : ISequenceLengthAttribute;

