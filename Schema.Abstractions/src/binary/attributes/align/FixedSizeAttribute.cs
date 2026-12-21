using System;

namespace schema.binary.attributes;

/// <summary>
/// Enforces an exact fixed serialized byte size for a schema container, skipping or padding trailing bytes as needed.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class |
    AttributeTargets.Struct |
    AttributeTargets.Field |
    AttributeTargets.Property)]
public sealed class FixedSizeAttribute : Attribute {
  public FixedSizeAttribute(uint sizeBytes) {
    this.SizeBytes = sizeBytes;
    this.HasConstSize = true;
  }

  public FixedSizeAttribute(string sizeMemberName) {
    this.SizeMemberName = sizeMemberName;
  }

  public uint SizeBytes { get; }
  public bool HasConstSize { get; }
  public string? SizeMemberName { get; }
  public byte FillByte { get; set; }
  public uint AlignEnd { get; set; }
}

