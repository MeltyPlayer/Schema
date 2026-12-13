using System;

namespace schema.binary.attributes;

/// <summary>
/// Maps a switch tag value to a concrete type (or <see langword="null"/>) for a discriminated union member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class SwitchCaseAttribute(
    object? tagValue,
    Type? targetType) : Attribute {
  public object? TagValue { get; } = tagValue;
  public Type? TargetType { get; } = targetType;
}

