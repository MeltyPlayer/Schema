using System;

namespace schema.binary.attributes;

/// <summary>
///   Populates the annotated non-serialized member from an enclosing ancestor that was provided via <see cref="ProvideToContextAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InjectFromContextAttribute : Attribute {
  public InjectFromContextAttribute() { }

  public InjectFromContextAttribute(object key) {
    this.Key = key;
  }

  public object? Key { get; set; }
}

