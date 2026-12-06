using System;


namespace schema.binary.attributes;

/// <summary>
///   Pointer that encodes the relative difference between some address and
///   the start of the containing stream.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToAttribute : Attribute {
  public WPointerToAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public string OtherMemberName { get; }
}