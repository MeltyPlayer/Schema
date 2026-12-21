using System;

namespace schema.binary.attributes;

/// <summary>
///   Reads a trailing nullable member only when at least <see cref="MinBytes"/> bytes remain
///   in the active stream or enclosing bounded scope.
///   When writing, emits the member if non-null.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RIfRemainingBytesAtLeastAttribute(uint minBytes) : Attribute {
  public IfConditionKind ConditionKind => IfConditionKind.RemainingBytesAtLeast;
  public uint MinBytes { get; } = minBytes;
}

