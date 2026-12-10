using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RStringLengthAttribute : Attribute {
  /// <summary>
  ///   Uses another field for the length. This separate field will only be used when
  ///   reading/writing.
  /// </summary>
  public RStringLengthAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public StringLengthType Method => StringLengthType.OTHER_MEMBER;

  public string OtherMemberName { get; }
}

