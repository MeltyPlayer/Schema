using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RByteLengthAttribute(string otherMemberName) : Attribute {
  public SequenceLengthType Method => SequenceLengthType.OtherMember;
  public string OtherMemberName { get; } = otherMemberName;
}

