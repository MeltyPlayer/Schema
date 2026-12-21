using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads a sequence from a table of nullable element pointers without emitting pointers on write, treating <c>nullValue</c> as <see langword="null"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RPointersToElementsOrNullAttribute
    : Attribute, IPointersToElementsAttribute {
  public RPointersToElementsOrNullAttribute(
      IntegerType pointerType,
      long nullValue = 0) {
    this.PointerType = pointerType;
    this.NullValue = nullValue;
  }

  public RPointersToElementsOrNullAttribute(
      Type pointerType,
      long nullValue = 0) {
    this.PointerType = WireTypeConverter.ToIntegerTypeOrUndefined(pointerType);
    this.NullValue = nullValue;
  }

  public IntegerType PointerType { get; }
  public long? NullValue { get; }
  public string? Base { get; set; }
  object? IPointersToElementsAttribute.BaseDeferred => null;
  object? IPointersToElementsAttribute.BaseLabel => null;
  public bool SelfRelative { get; set; }
  public bool FromEnd { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  public bool NullIfZeroResolved { get; set; }
  public ulong AddressMask { get; set; }
  public string? Resolver { get; set; }
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="RPointersToElementsOrNullAttribute"/>
/// <typeparam name="T">Integer type used for each pointer entry.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsOrNullAttribute<T>(long nullValue = 0)
    : RPointersToElementsOrNullAttribute(typeof(T), nullValue);
#endif

