using System;


namespace schema.binary.attributes;

public class RIfBooleanAttribute : Attribute {
  public RIfBooleanAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public IfBooleanSourceType SourceType => IfBooleanSourceType.OTHER_MEMBER;
  public string OtherMemberName { get; }
}