using System;


namespace schema.binary.attributes;

/// <summary>
///   Advances or pads the stream position to a multiple of the specified alignment after reading or writing the annotated member or container.
/// </summary>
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