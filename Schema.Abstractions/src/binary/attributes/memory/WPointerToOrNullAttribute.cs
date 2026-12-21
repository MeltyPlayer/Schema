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
  public long NullValue { get; set; }
  long? IWPointerToAttribute.NullValue => this.NullValue;
  public string? Base { get; set; }
  public object? BaseDeferred { get; set; }
  public object? BaseLabel { get; set; }
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  public bool NullWhenEmpty { get; set; }
  public string? NullWhen { get; set; }
  public string? NullIfNot { get; set; }
}