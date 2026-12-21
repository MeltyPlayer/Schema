using System;

namespace schema.binary.attributes;

/// <summary>
///   Sets or clears <see cref="Flag"/> in the annotated flag field or property during writes based on
///   whether <see cref="OtherMemberName"/> is <c>null</c>, preserving all other bits.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public sealed class WIsNullFlagAttribute(object flag, string otherMemberName) : Attribute {
  public object Flag { get; } = flag;
  public string OtherMemberName { get; } = otherMemberName;
}

