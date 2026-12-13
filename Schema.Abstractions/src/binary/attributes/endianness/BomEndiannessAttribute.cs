using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Class |
                AttributeTargets.Struct |
                AttributeTargets.Field |
                AttributeTargets.Property)]
public sealed class BomEndiannessAttribute(ushort bigEndianBom = 0xFEFF)
    : Attribute {
  public ushort BigEndianBom { get; } = bigEndianBom;
}

