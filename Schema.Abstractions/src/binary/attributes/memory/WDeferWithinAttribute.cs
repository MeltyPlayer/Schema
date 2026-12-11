using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class WDeferWithinAttribute(string name) : Attribute {
  public string Name { get; } = name;
}
