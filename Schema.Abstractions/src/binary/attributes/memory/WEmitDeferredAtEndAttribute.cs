using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct,
                AllowMultiple = true)]
public sealed class WEmitDeferredAtEndAttribute(string name) : Attribute {
  public string Name { get; } = name;
}
