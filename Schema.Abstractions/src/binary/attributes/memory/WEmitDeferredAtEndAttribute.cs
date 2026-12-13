using System;

namespace schema.binary.attributes;

/// <summary>
///   Flushes and writes all items deferred to the named queue at the end of the annotated container.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct,
                AllowMultiple = true)]
public sealed class WEmitDeferredAtEndAttribute(string name) : Attribute {
  public string Name { get; } = name;
}
