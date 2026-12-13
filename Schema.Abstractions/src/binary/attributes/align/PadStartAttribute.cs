using System;

namespace schema.binary.attributes;

/// <summary>
///   Skips or writes a fixed number of padding bytes before reading or writing the annotated member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class PadStartAttribute(uint count) : Attribute {
  public uint Count { get; } = count;
  public byte FillByte { get; set; } = 0;
}

