using System;

namespace schema.binary.attributes;

/// <summary>
///   Reads the annotated nullable member only when the specified boolean member is <c>false</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RIfNotAttribute(string otherMemberName) : Attribute {
  public IfSourceType SourceType => IfSourceType.OtherMember;
  public IfConditionKind ConditionKind => IfConditionKind.BooleanFalse;
  public string OtherMemberName { get; } = otherMemberName;
}

