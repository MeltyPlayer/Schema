using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class SwitchCaseAttribute(
    object? tagValue,
    Type? targetType) : Attribute {
  public object? TagValue { get; } = tagValue;
  public Type? TargetType { get; } = targetType;
}

