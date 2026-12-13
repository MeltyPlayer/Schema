namespace schema.binary.attributes;

/// <summary>
///   Bound form of <see cref="WCharCountOfAttribute"/> and
///   <see cref="WStringByteCountOfAttribute"/>.
/// </summary>
public sealed record BoundLengthOfString(
    IMemberReference OtherMember,
    bool IsByteLength = false);
