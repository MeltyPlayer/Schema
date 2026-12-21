using System;

namespace schema.binary.attributes;

/// <summary>
///   Flushes and writes all items deferred to the named queue immediately before the annotated member or method.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method,
                AllowMultiple = true)]
public sealed class WEmitDeferredAtAttribute : Attribute {
  public WEmitDeferredAtAttribute(string name) {
    this.Name = name;
    this.Key = name;
  }

  public WEmitDeferredAtAttribute(object key) {
    this.Name = key as string ?? string.Empty;
    this.Key = key;
  }

  public string Name { get; }
  public object Key { get; }
  public uint Align { get; set; }
}

