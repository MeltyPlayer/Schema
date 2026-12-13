using System;

namespace schema.binary.attributes;

/// <summary>
///   Attribute for specifying that an integer represents the total byte length of
///   one or more fixed-size-element sequences.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public class WSequenceByteCountOfAttribute(string otherMemberName) : Attribute {
  public string OtherMemberName { get; } = otherMemberName;
}

