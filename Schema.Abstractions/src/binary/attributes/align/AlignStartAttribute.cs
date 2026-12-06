using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class AlignStartAttribute : Attribute {
  public AlignStartAttribute(uint align) {
    this.Method = AlignSourceType.CONST;
    this.ConstAlign = align;
  }

  public AlignStartAttribute(string otherMemberName) {
    this.Method = AlignSourceType.OTHER_MEMBER;
    this.OtherMemberName = otherMemberName;
  }

  public AlignSourceType Method { get; }
  public uint ConstAlign { get; }
  public string? OtherMemberName { get; }
}