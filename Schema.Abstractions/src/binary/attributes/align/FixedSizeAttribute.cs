using System;

namespace schema.binary.attributes;

/// <summary>
/// Enforces an exact fixed serialized byte size for a schema container, skipping or padding trailing bytes as needed.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class FixedSizeAttribute(uint sizeBytes) : Attribute {
  public uint SizeBytes { get; } = sizeBytes;
  public byte FillByte { get; set; }
}

