using System;


namespace schema.binary.attributes;

public interface IWPointerToAttribute {
  string OtherMemberName { get; }
  long? NullValue { get; }
  string? Base { get; }
  string? BaseSection { get; }
  bool SelfRelative { get; }
}

/// <summary>
///   Pointer that encodes the relative difference between some address and
///   a base offset (by default, the start of the containing local space/stream).
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToAttribute : Attribute, IWPointerToAttribute {
  public WPointerToAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public string OtherMemberName { get; }
  long? IWPointerToAttribute.NullValue => null;
  public string? Base { get; set; }
  public string? BaseSection { get; set; }
  public bool SelfRelative { get; set; }
}