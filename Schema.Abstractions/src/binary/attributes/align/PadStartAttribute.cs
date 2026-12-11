using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class PadStartAttribute(uint count) : Attribute {
  public uint Count { get; } = count;
  public byte FillByte { get; set; } = 0;
}

