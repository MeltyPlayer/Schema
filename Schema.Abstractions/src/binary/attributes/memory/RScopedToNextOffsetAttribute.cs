using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RScopedToNextOffsetAttribute(string offsetsMemberName)
    : Attribute {
  public string OffsetsMemberName { get; } = offsetsMemberName;
  public string? EndOffset { get; set; }
  public string? TotalSize { get; set; }
  public int IncludedHeaderBytes { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
}

