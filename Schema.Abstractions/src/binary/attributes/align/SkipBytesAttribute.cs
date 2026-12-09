using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SkipBytesAttribute(uint count) : Attribute {
  public uint Count { get; } = count;
}

