using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads a sequence using a total byte count from another member; pair with <see cref="WSequenceByteCountOfAttribute"/> when writing.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RSequenceByteCountAttribute(string otherMemberName) : Attribute {
  public SequenceCountType Method => SequenceCountType.OtherMember;
  public string OtherMemberName { get; } = otherMemberName;
}

