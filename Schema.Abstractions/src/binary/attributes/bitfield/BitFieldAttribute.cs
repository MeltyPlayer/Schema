using System;

using schema.binary.attributes;


namespace schema.binary;

/// <summary>
///   Generates a bit-packed <c>partial struct</c> backed by a single unsigned
///   integer <see cref="BackingType"/> and partial properties annotated with
///   <see cref="BitsAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class BitFieldAttribute : Attribute {
  public BitFieldAttribute(
      SchemaIntegerType backingType,
      BitOrder bitOrder = BitOrder.LsbFirst) {
    this.BackingType = backingType;
    this.BitOrder = bitOrder;
  }

  public SchemaIntegerType BackingType { get; }
  public BitOrder BitOrder { get; set; }
  public bool AllowUnusedBits { get; set; }
}

