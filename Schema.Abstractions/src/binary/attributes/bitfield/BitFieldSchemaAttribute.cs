using System;


namespace schema.binary.attributes;

/// <summary>
///   Generates a bit-packed <c>partial struct</c> backed by a single unsigned
///   integer <see cref="BackingType"/> and partial properties annotated with
///   <see cref="BitsAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Struct)]
public class BitFieldSchemaAttribute : Attribute {
  public BitFieldSchemaAttribute(
      IntegerType backingType,
      BitOrder bitOrder = BitOrder.LsbFirst) {
    this.BackingType = backingType;
    this.BitOrder = bitOrder;
  }

  public BitFieldSchemaAttribute(
      Type backingType,
      BitOrder bitOrder = BitOrder.LsbFirst) {
    this.BackingType =
        WireTypeConverter.ToIntegerTypeOrUndefined(backingType);
    this.BitOrder = bitOrder;
  }

  public IntegerType BackingType { get; }
  public BitOrder BitOrder { get; set; }
  public bool AllowUnusedBits { get; set; }
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="BitFieldSchemaAttribute"/>
/// <typeparam name="T">An unsigned integer type representing the bitfield backing storage.</typeparam>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class BitFieldSchemaAttribute<T>(BitOrder bitOrder = BitOrder.LsbFirst)
    : BitFieldSchemaAttribute(typeof(T), bitOrder);
#endif

