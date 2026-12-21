using System;

namespace schema.binary.attributes;

/// <summary>
/// Maps an inclusive range of integral or enum switch tag values to a concrete type (or <see langword="null"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class SwitchCaseRangeAttribute(
    object startTagValue,
    object endTagValue,
    Type? targetType) : Attribute {
  public object StartTagValue { get; } = startTagValue;
  public object EndTagValue { get; } = endTagValue;
  public Type? TargetType { get; } = targetType;
}

