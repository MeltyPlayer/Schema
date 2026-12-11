using System;


namespace schema.binary.attributes;

public class RIfAttribute : Attribute {
  public RIfAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public IfSourceType SourceType => IfSourceType.OtherMember;
  public string OtherMemberName { get; }
}

