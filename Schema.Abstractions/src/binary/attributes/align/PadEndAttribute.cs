using System;

namespace schema.binary.attributes;

/// <summary>
///   Skips or writes a fixed number of padding bytes after reading or writing the annotated member or container.
/// </summary>
[AttributeUsage(AttributeTargets.Class |
                AttributeTargets.Struct |
                AttributeTargets.Field |
                AttributeTargets.Property)]
public sealed class PadEndAttribute(uint count) : Attribute {
  public uint Count { get; } = count;
  public byte FillByte { get; set; } = 0;
}

