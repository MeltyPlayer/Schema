using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RSequenceByteCountAttribute(string otherMemberName) : Attribute {
  public SequenceCountType Method => SequenceCountType.OtherMember;
  public string OtherMemberName { get; } = otherMemberName;
}

