using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Class |
                AttributeTargets.Struct |
                AttributeTargets.Field |
                AttributeTargets.Property)]
public sealed class PadEndAttribute(uint count) : Attribute {
  public uint Count { get; } = count;
  public byte FillByte { get; set; } = 0;
}

