using System;


namespace schema.binary.attributes;

/// <summary>
///   Attribute specifying that an integer member represents the encoded byte
///   length of a target string member when writing.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property,
                AllowMultiple = true)]
public class WStringByteCountOfAttribute : Attribute {
  public WStringByteCountOfAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public string OtherMemberName { get; }
}

