using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RIfAttribute : Attribute {
  public RIfAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
    this.ConditionKind = IfConditionKind.BooleanTrue;
  }

  public RIfAttribute(
      string otherMemberName,
      IfCompare compareOp,
      object compareValue) {
    this.OtherMemberName = otherMemberName;
    this.ConditionKind = IfConditionKind.Compare;
    this.CompareOp = compareOp;
    this.CompareValue = compareValue;
  }

  public IfSourceType SourceType => IfSourceType.OtherMember;
  public IfConditionKind ConditionKind { get; }
  public string OtherMemberName { get; }
  public IfCompare CompareOp { get; }
  public object? CompareValue { get; }
}
