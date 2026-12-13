using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RAtPointerOrNullAttribute(string offsetName, long nullValue = 0)
    : Attribute, IAtPointerAttribute {
  public string? OffsetName { get; } = offsetName;
  public long? ConstOffset => null;
  public long? NullValue { get; } = nullValue;
  public string? Base { get; set; }
  public bool SelfRelative { get; set; }
  public bool FromEnd { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long SubtractBase { get; set; }
  public ulong AddressMask { get; set; }
}