using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ScopedSizeAttribute : Attribute {
  public ScopedSizeAttribute(SchemaIntegerType sizeType,
                             int sizeOffset = 0) {
    this.Method = ScopedSizeType.IMMEDIATE_VALUE;
    this.SizeType = sizeType;
    this.SizeOffset = sizeOffset;
  }

  public ScopedSizeAttribute(uint constSize) {
    this.Method = ScopedSizeType.CONST_SIZE;
    this.ConstSize = constSize;
  }

  public ScopedSizeType Method { get; }
  public SchemaIntegerType SizeType { get; }
  public uint ConstSize { get; }
  public int SizeOffset { get; }
}

