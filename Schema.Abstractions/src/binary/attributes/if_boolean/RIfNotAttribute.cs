using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RIfNotAttribute(string otherMemberName) : Attribute {
  public IfSourceType SourceType => IfSourceType.OtherMember;
  public IfConditionKind ConditionKind => IfConditionKind.BooleanFalse;
  public string OtherMemberName { get; } = otherMemberName;
}

