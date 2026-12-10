using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RAtPositionAttribute : Attribute, IAtPositionAttribute {
  public RAtPositionAttribute(string offsetName) {
    this.OffsetName = offsetName;
  }

  public RAtPositionAttribute(long offset) {
    this.ConstOffset = offset;
  }

  public string? OffsetName { get; }
  public long? ConstOffset { get; }
  public long? NullValue => null;
  public string? Base { get; set; }
  public bool SelfRelative { get; set; }
}