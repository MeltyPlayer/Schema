using System;


namespace schema.binary.attributes;

/// <summary>
///   Asserts that the stream contains a fixed magic string when reading and
///   writes the exact string when writing, without requiring a backing field
///   or property on the container.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct |
    AttributeTargets.Field | AttributeTargets.Property,
    AllowMultiple = true)]
public sealed class MagicAttribute : Attribute {
  public MagicAttribute(
      string value,
      StringEncodingType encoding = StringEncodingType.Ascii,
      bool nullTerminated = false) {
    this.Value = value;
    this.Encoding = encoding;
    this.NullTerminated = nullTerminated;
  }

  public string Value { get; }
  public StringEncodingType Encoding { get; set; }
  public bool NullTerminated { get; set; }
}

