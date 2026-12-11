namespace schema.binary.attributes;

public interface ISequenceLengthAttribute {
  SequenceLengthType Method { get; }
  SchemaIntegerType LengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="SequenceLengthAttribute"/> and
///   <see cref="RSequenceLengthAttribute"/>.
/// </summary>
public sealed record BoundSequenceLength(
    SequenceLengthType Method,
    SchemaIntegerType LengthType,
    IMemberReference? OtherMember,
    uint ConstLength) : ISequenceLengthAttribute;

