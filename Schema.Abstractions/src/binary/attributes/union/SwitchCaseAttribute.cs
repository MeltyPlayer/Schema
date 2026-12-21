using System;

namespace schema.binary.attributes;

/// <summary>
/// Maps one or more switch tag values to a concrete type (or <see langword="null"/>) for a discriminated union member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class SwitchCaseAttribute : Attribute {
  public SwitchCaseAttribute(object? tagValue, Type? targetType) {
    this.TagValue = tagValue;
    this.TagValues = [tagValue];
    this.TargetType = targetType;
  }

  public SwitchCaseAttribute(Type? targetType, params object?[] tagValues) {
    var values = tagValues ?? [];
    this.TagValues = values;
    this.TagValue = values.Length > 0 ? values[0] : null;
    this.TargetType = targetType;
  }

  public object? TagValue { get; }
  public object?[] TagValues { get; }
  public Type? TargetType { get; }
}
