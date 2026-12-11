using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RCharCountAttribute : Attribute {
  /// <summary>
  ///   Uses another field for the length. This separate field will only be used when
  ///   reading/writing.
  /// </summary>
  public RCharCountAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public StringLengthType Method => StringLengthType.OtherMember;

  public string OtherMemberName { get; }
}

