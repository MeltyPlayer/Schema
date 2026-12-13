using System;


namespace schema.binary.attributes;

/// <summary>
///   Advances or pads the stream position to a multiple of the specified alignment
///   before reading or writing each element in the annotated sequence.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class ElementAlignStartAttribute : Attribute {
  public ElementAlignStartAttribute(uint align) {
    this.Method = AlignSourceType.Const;
    this.ConstAlign = align;
  }

  public ElementAlignStartAttribute(string otherMemberName) {
    this.Method = AlignSourceType.OtherMember;
    this.OtherMemberName = otherMemberName;
  }

  public AlignSourceType Method { get; }
  public uint ConstAlign { get; }
  public string? OtherMemberName { get; }
  public byte FillByte { get; set; } = 0;
}

