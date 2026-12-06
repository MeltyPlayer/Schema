using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RStringLengthSourceAttribute : Attribute {
  /// <summary>
  ///   Uses another field for the length. This separate field will only be used when
  ///   reading/writing.
  /// </summary>
  public RStringLengthSourceAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public StringLengthSourceType Method => StringLengthSourceType.OTHER_MEMBER;

  public string OtherMemberName { get; }
}