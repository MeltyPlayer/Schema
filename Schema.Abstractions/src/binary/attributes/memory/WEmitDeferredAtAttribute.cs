using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method,
                AllowMultiple = true)]
public sealed class WEmitDeferredAtAttribute(string name) : Attribute {
  public string Name { get; } = name;
}

