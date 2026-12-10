using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class WDeferToQueueAttribute(string name) : Attribute {
  public string Name { get; } = name;
}
