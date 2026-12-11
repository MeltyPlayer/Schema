using System;


namespace schema.binary.attributes;

/// <summary>
///   Specifies a fallback target type (or <c>null</c>) for a
///   <see cref="SwitchOnAttribute"/> union member when the tag value does not
///   match any declared <see cref="SwitchCaseAttribute"/>.
/// </summary>
[AttributeUsage(
    AttributeTargets.Field | AttributeTargets.Property,
    AllowMultiple = false)]
public sealed class SwitchDefaultAttribute : Attribute {
  public SwitchDefaultAttribute(Type? targetType) {
    this.TargetType = targetType;
  }

  public Type? TargetType { get; }
}

