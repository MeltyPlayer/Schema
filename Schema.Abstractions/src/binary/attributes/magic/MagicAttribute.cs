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
      TextEncoding encoding = TextEncoding.Ascii,
      bool nullTerminated = false) {
    this.Value = value;
    this.Encoding = encoding;
    this.NullTerminated = nullTerminated;
  }

  public string Value { get; }
  public TextEncoding Encoding { get; set; }
  public bool NullTerminated { get; set; }

  /// <summary>
  ///   When <see langword="true"/>, reverses the fixed-width byte sequence of
  ///   <see cref="Value"/> on the wire (for endian-swapped 4CC magic strings such as <c>"NODE"</c> stored as <c>"EDON"</c>).
  /// </summary>
  public bool ReverseBytes { get; set; }
}

