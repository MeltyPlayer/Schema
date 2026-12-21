using System;


namespace schema.binary.attributes;

public interface IWPointerToAttribute {
  string OtherMemberName { get; }
  long? NullValue { get; }
  string? Base { get; }
  string? BaseQueue { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long PointerOrigin { get; }
}

/// <summary>
///   Pointer that encodes the relative difference between some address and
///   a base offset (by default, the start of the containing position scope/stream).
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToAttribute : Attribute, IWPointerToAttribute {
  public WPointerToAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public string OtherMemberName { get; }
  long? IWPointerToAttribute.NullValue => null;
  public string? Base { get; set; }
  public string? BaseQueue { get; set; }
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
}