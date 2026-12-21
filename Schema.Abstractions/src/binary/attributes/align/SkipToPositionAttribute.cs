using System;

namespace schema.binary.attributes;

/// <summary>
/// Advances monotonically forward to a container-relative byte offset before reading or writing the annotated member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SkipToPositionAttribute(long bytePosition) : Attribute {
  public long BytePosition { get; } = bytePosition;
  public byte FillByte { get; set; }
}

