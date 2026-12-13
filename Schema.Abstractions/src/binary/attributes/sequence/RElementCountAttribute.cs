using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RElementCountAttribute : Attribute {
  /// <summary>
  ///   Uses another integer field for the length. This separate field will
  ///   only be used when reading.
  /// </summary>
  public RElementCountAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public SequenceCountType Method
    => SequenceCountType.OtherMember;

  public string OtherMemberName { get; }
}

