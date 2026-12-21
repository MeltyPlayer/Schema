using System;

namespace schema.binary.attributes;

/// <summary>
///   Defers writing the annotated member into the named queue instead of writing it inline at its declaration position.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class WDeferToAttribute : Attribute {
  public WDeferToAttribute(string name) {
    this.Name = name;
    this.Key = name;
  }

  public WDeferToAttribute(object key) {
    this.Name = key as string ?? string.Empty;
    this.Key = key;
  }

  public string Name { get; }
  public object Key { get; }
}
