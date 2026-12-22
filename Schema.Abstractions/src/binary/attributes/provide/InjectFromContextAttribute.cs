using System;

namespace schema.binary.attributes;

/// <summary>
///   Populates the annotated non-serialized member or constructor parameter from an enclosing ancestor that was provided via <see cref="ProvideToContextAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class InjectFromContextAttribute : Attribute {
  public InjectFromContextAttribute() { }

  public InjectFromContextAttribute(object key) {
    this.Key = key;
  }

  public object? Key { get; set; }
}

