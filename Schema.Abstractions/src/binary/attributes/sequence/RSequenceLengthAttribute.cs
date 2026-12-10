using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RSequenceLengthAttribute : Attribute {
  /// <summary>
  ///   Uses another integer field for the length. This separate field will
  ///   only be used when reading.
  /// </summary>
  public RSequenceLengthAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public SequenceLengthType Method
    => SequenceLengthType.OTHER_MEMBER;

  public string OtherMemberName { get; }
}

