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
public sealed class ProvideToContextAttribute(Type? exportedType = null) : Attribute {
  public Type? ExportedType { get; } = exportedType;
}

