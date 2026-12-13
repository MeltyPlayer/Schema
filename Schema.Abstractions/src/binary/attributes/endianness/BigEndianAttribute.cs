using System;


namespace schema.binary.attributes;

/// <summary>
///   Shorthand for <c>[Endianness(Endianness.BigEndian)]</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class |
                AttributeTargets.Struct |
                AttributeTargets.Field |
                AttributeTargets.Property)]
public class BigEndianAttribute : EndiannessAttribute {
  public BigEndianAttribute() : base(Endianness.BigEndian) { }
}

