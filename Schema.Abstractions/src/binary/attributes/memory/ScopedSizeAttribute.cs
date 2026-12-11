using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ScopedSizeAttribute : Attribute {
  public ScopedSizeAttribute(SchemaIntegerType sizeType,
                             int includedHeaderBytes = 0) {
    this.Method = ScopedSizeType.ImmediateValue;
    this.SizeType = sizeType;
    this.IncludedHeaderBytes = includedHeaderBytes;
  }

  public ScopedSizeAttribute(uint constSize) {
    this.Method = ScopedSizeType.ConstSize;
    this.ConstSize = constSize;
  }

  public ScopedSizeType Method { get; }
  public SchemaIntegerType SizeType { get; }
  public uint ConstSize { get; }
  public int IncludedHeaderBytes { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
}

