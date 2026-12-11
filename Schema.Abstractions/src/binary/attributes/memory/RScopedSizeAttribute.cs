using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RScopedSizeAttribute(
    string otherMemberName,
    int includedHeaderBytes = 0) : Attribute {
  public ScopedSizeType Method => ScopedSizeType.OtherMember;
  public string OtherMemberName { get; } = otherMemberName;
  public int IncludedHeaderBytes { get; set; } = includedHeaderBytes;
  public uint BytesPerUnit { get; set; } = 1;
}

