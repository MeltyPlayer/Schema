using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RSubreadSizeSourceAttribute(
    string otherMemberName,
    int sizeOffset = 0) : Attribute {
  public SubreadSizeSourceType Method => SubreadSizeSourceType.OTHER_MEMBER;
  public string OtherMemberName { get; } = otherMemberName;
  public int SizeOffset { get; } = sizeOffset;
}

