using System;


namespace schema.binary.attributes;

/// <summary>
///   Pointer that encodes the relative difference between some address and
///   the start of the containing stream. Null values
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToOrNullAttribute : Attribute, IWPointerToAttribute {
  public WPointerToOrNullAttribute(string otherMemberName,
                                   long nullValue = 0) {
    this.OtherMemberName = otherMemberName;
    this.NullValue = nullValue;
  }

  public string OtherMemberName { get; }
  public long NullValue { get; }
  long? IWPointerToAttribute.NullValue => this.NullValue;
  public string? Base { get; set; }
  public string? BaseQueue { get; set; }
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
}