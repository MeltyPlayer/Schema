using System;

namespace schema.binary.attributes;

/// <summary>
///   Reads the annotated nullable member only when the specified bit flag is set on another enum or integer member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RIfFlagAttribute(string otherMemberName, object flag)
    : Attribute {
  public IfSourceType SourceType => IfSourceType.OtherMember;
  public IfConditionKind ConditionKind => IfConditionKind.FlagSet;
  public string OtherMemberName { get; } = otherMemberName;
  public object Flag { get; } = flag;
}

