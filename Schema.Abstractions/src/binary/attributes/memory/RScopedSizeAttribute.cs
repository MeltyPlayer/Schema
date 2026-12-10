using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RScopedSizeAttribute(
    string otherMemberName,
    int sizeOffset = 0) : Attribute {
  public ScopedSizeType Method => ScopedSizeType.OTHER_MEMBER;
  public string OtherMemberName { get; } = otherMemberName;
  public int SizeOffset { get; } = sizeOffset;
}

