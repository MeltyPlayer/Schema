using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RAtPointerAttribute : Attribute, IAtPointerAttribute {
  public RAtPointerAttribute(string offsetName) {
    this.OffsetName = offsetName;
  }

  public RAtPointerAttribute(long offset) {
    this.ConstOffset = offset;
  }

  public string? OffsetName { get; }
  public long? ConstOffset { get; }
  public long? NullValue => null;
  public string? Base { get; set; }
  public bool SelfRelative { get; set; }
  public bool FromEnd { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long SubtractBase { get; set; }
  public ulong AddressMask { get; set; }
}