using System;

namespace schema.binary.attributes;

/// <summary>
/// Selects the concrete type of a union member based on the value of another member on read and write.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SwitchOnAttribute(string tagMemberName) : Attribute {
  public string TagMemberName { get; } = tagMemberName;
}

