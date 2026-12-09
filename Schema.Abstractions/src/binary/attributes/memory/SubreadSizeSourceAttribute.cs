using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SubreadSizeSourceAttribute : Attribute {
  public SubreadSizeSourceAttribute(SchemaIntegerType sizeType,
                                    int sizeOffset = 0) {
    this.Method = SubreadSizeSourceType.IMMEDIATE_VALUE;
    this.SizeType = sizeType;
    this.SizeOffset = sizeOffset;
  }

  public SubreadSizeSourceAttribute(uint constSize) {
    this.Method = SubreadSizeSourceType.CONST_SIZE;
    this.ConstSize = constSize;
  }

  public SubreadSizeSourceType Method { get; }
  public SchemaIntegerType SizeType { get; }
  public uint ConstSize { get; }
  public int SizeOffset { get; }
}

