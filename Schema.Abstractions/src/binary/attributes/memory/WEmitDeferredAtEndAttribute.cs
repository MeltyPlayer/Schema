using System;

namespace schema.binary.attributes;

/// <summary>
///   Flushes and writes all items deferred to the named queue at the end of the annotated container.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct,
                AllowMultiple = true)]
public sealed class WEmitDeferredAtEndAttribute : Attribute {
  public WEmitDeferredAtEndAttribute(string name) {
    this.Name = name;
    this.Key = name;
  }

  public WEmitDeferredAtEndAttribute(object key) {
    this.Name = key as string ?? string.Empty;
    this.Key = key;
  }

  public string Name { get; }
  public object Key { get; }
  public uint Align { get; set; }
}
