using System;


namespace schema.binary.attributes;

/// <summary>
///   Reads and writes a 16-bit byte-order mark (BOM) on a <c>ushort</c> or <see cref="Endianness"/> member and applies its byte order to subsequent fields in scope.
/// </summary>
[AttributeUsage(AttributeTargets.Class |
                AttributeTargets.Struct |
                AttributeTargets.Field |
                AttributeTargets.Property)]
public sealed class BomEndiannessAttribute(ushort bigEndianBom = 0xFEFF)
    : Attribute {
  public ushort BigEndianBom { get; } = bigEndianBom;
}

