using System;

namespace schema.binary.attributes;

/// <summary>
///   Flushes and writes all items deferred to the named queue immediately before the annotated member or method.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method,
                AllowMultiple = true)]
public sealed class WEmitDeferredAtAttribute(string name) : Attribute {
  public string Name { get; } = name;
}

