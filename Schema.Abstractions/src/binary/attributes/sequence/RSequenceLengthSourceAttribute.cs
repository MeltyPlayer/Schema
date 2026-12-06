using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RSequenceLengthSourceAttribute : Attribute {
  /// <summary>
  ///   Uses another integer field for the length. This separate field will
  ///   only be used when reading.
  /// </summary>
  public RSequenceLengthSourceAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public SequenceLengthSourceType Method
    => SequenceLengthSourceType.OTHER_MEMBER;

  public string OtherMemberName { get; }
}