using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Class |
                AttributeTargets.Struct |
                AttributeTargets.Field |
                AttributeTargets.Property)]
public class AlignEndAttribute : Attribute {
  public AlignEndAttribute(uint align) {
    this.Method = AlignSourceType.Const;
    this.ConstAlign = align;
  }

  public AlignEndAttribute(string otherMemberName) {
    this.Method = AlignSourceType.OtherMember;
    this.OtherMemberName = otherMemberName;
  }

  public AlignSourceType Method { get; }
  public uint ConstAlign { get; }
  public string? OtherMemberName { get; }
  public byte FillByte { get; set; } = 0;
}