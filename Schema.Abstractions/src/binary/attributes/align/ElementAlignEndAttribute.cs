using System;


namespace schema.binary.attributes;

/// <summary>
///   Advances or pads the stream position to a multiple of the specified alignment
///   after reading or writing each element in the annotated sequence. For
///   <see cref="SwitchOnElementsAttribute"/> sequences with a <c>SizeType</c>,
///   alignment is applied outside each element's scoped size.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class ElementAlignEndAttribute : Attribute {
  public ElementAlignEndAttribute(uint align) {
    this.Method = AlignSourceType.Const;
    this.ConstAlign = align;
  }

  public ElementAlignEndAttribute(string otherMemberName) {
    this.Method = AlignSourceType.OtherMember;
    this.OtherMemberName = otherMemberName;
  }

  public AlignSourceType Method { get; }
  public uint ConstAlign { get; }
  public string? OtherMemberName { get; }
  public byte FillByte { get; set; } = 0;
}

