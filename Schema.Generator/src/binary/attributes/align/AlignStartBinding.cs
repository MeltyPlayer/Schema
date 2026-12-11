namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="AlignStartAttribute"/>.</summary>
public sealed record BoundAlignStart(
    AlignSourceType Method,
    uint ConstAlign,
    IMemberReference? OtherMember,
    byte FillByte = 0);
