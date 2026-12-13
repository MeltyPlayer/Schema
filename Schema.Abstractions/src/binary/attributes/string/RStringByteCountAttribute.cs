using System;


namespace schema.binary.attributes;

/// <summary>
/// Reads a string using a byte count from another member; pair with <see cref="WStringByteCountOfAttribute"/> when writing.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RStringByteCountAttribute : Attribute {
  /// <summary>
  ///   Uses another integer member for the string's byte length when reading.
  /// </summary>
  public RStringByteCountAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public StringCountType Method => StringCountType.OtherMember;

  public string OtherMemberName { get; }

  public char PadChar { get; set; } = '\0';
  public bool TrimPadding { get; set; } = true;
}

