using System;

namespace schema.binary.attributes;

/// <summary>
///   Defers writing the annotated member into the named queue instead of writing it inline at its declaration position.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class WDeferToAttribute(string name) : Attribute {
  public string Name { get; } = name;
}
