using System;


namespace schema.binary.attributes;

/// <summary>
///   Shorthand for <c>[Endianness(Endianness.LittleEndian)]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class |
                AttributeTargets.Struct |
                AttributeTargets.Field |
                AttributeTargets.Property)]
public class LittleEndianAttribute : EndiannessAttribute {
  public LittleEndianAttribute() : base(Endianness.LittleEndian) { }
}

