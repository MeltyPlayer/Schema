using System;

namespace schema.binary.attributes;

/// <summary>
///   Reads each element of an archive sequence within a bounded window sliced between adjacent entries of an offset table.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RScopedToNextOffsetAttribute(string offsetsMemberName)
    : Attribute {
  public string OffsetsMemberName { get; } = offsetsMemberName;
  public string? EndOffset { get; set; }
  public string? TotalSize { get; set; }
  public int IncludedHeaderBytes { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public bool SkipZero { get; set; }
  public string[]? SiblingOffsets { get; set; }
}

