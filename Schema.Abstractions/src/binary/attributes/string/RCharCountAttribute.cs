using System;


namespace schema.binary.attributes;

/// <summary>
/// Reads a string using a character count from another member; pair with <see cref="WCharCountOfAttribute"/> when writing.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RCharCountAttribute : Attribute {
  /// <summary>
  ///   Uses another field for the length. This separate field will only be used when
  ///   reading/writing.
  /// </summary>
  public RCharCountAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public StringCountType Method => StringCountType.OtherMember;

  public string OtherMemberName { get; }

  public char PadChar { get; set; } = '\0';
  public bool TrimPadding { get; set; } = true;
}

