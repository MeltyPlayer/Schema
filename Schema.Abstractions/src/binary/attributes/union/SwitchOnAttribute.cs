using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SwitchOnAttribute(string tagMemberName) : Attribute {
  public string TagMemberName { get; } = tagMemberName;
}

