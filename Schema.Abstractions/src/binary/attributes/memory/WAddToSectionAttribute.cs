using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class WAddToSectionAttribute(string name, uint align = 1)
    : Attribute {
  public string Name { get; } = name;
  public uint Align { get; } = align;
}

