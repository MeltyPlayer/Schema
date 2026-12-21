using System;

namespace schema.binary.attributes;

/// <summary>
/// Advances monotonically forward to a container-relative byte offset before reading or writing the annotated member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SkipToPositionAttribute : Attribute {
  public SkipToPositionAttribute(long bytePosition) {
    this.BytePosition = bytePosition;
    this.HasConstPosition = true;
  }

  public SkipToPositionAttribute(string bytePositionMemberName) {
    this.BytePositionMemberName = bytePositionMemberName;
  }

  public long BytePosition { get; }
  public bool HasConstPosition { get; }
  public string? BytePositionMemberName { get; }
  public byte FillByte { get; set; }
}

