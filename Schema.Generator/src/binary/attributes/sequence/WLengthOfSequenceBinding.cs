namespace schema.binary.attributes;

/// <summary>
///   Bound form of <see cref="WElementCountOfAttribute"/> and
///   <see cref="WSequenceByteCountOfAttribute"/>.
/// </summary>
public sealed record BoundLengthOfSequence(
    IMemberReference OtherMember,
    bool IsByteLength = false);
