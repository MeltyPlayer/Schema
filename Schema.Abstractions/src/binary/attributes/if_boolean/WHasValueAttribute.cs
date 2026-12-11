using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class WHasValueAttribute(string otherMemberName) : Attribute {
  public string OtherMemberName { get; } = otherMemberName;
}

