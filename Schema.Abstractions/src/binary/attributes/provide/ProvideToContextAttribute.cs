using System;

namespace schema.binary.attributes;

/// <summary>
///   Exports the annotated container or member into context so subsequent descendant members can receive it via <see cref="InjectFromContextAttribute"/>.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class |
    AttributeTargets.Struct |
    AttributeTargets.Field |
    AttributeTargets.Property,
    AllowMultiple = true)]
public sealed class ProvideToContextAttribute : Attribute {
  public ProvideToContextAttribute(Type? exportedType = null) {
    this.ExportedType = exportedType;
  }

  public ProvideToContextAttribute(object key) {
    this.Key = key;
  }

  public ProvideToContextAttribute(Type? exportedType, object? key) {
    this.ExportedType = exportedType;
    this.Key = key;
  }

  public Type? ExportedType { get; }
  public object? Key { get; set; }
}

