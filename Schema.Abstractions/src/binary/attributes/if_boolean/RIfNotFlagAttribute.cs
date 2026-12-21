using System;

namespace schema.binary.attributes;

/// <summary>
///   Reads the annotated nullable member only when the specified bit flag is not set on another enum or integer member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RIfNotFlagAttribute(string otherMemberName, object flag)
    : Attribute {
  public IfSourceType SourceType => IfSourceType.OtherMember;
  public IfConditionKind ConditionKind => IfConditionKind.FlagNotSet;
  public string OtherMemberName { get; } = otherMemberName;
  public object Flag { get; } = flag;
}

