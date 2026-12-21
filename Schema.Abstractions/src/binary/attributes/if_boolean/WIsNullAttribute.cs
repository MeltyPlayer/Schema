using System;

namespace schema.binary.attributes;

/// <summary>
///   Writes whether the referenced nullable member is <c>null</c> (<c>1</c>) or non-null (<c>0</c>) as the value of this boolean or integer field.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class WIsNullAttribute(string otherMemberName) : Attribute {
  public string OtherMemberName { get; } = otherMemberName;
}

