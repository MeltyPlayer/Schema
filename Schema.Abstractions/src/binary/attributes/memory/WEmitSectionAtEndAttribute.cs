using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct,
                AllowMultiple = true)]
public sealed class WEmitSectionAtEndAttribute(string name, uint align = 1)
    : Attribute {
  public string Name { get; } = name;
  public uint Align { get; } = align;
}

