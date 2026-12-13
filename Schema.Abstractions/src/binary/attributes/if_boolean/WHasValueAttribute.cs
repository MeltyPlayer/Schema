using System;

namespace schema.binary.attributes;

/// <summary>
///   Writes whether the referenced nullable member is non-null (<c>1</c>) or <c>null</c> (<c>0</c>) as the value of this boolean field.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class WHasValueAttribute(string otherMemberName) : Attribute {
  public string OtherMemberName { get; } = otherMemberName;
}

