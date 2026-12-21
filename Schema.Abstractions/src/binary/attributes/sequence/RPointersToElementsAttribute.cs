using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads a sequence from a table of non-null element pointers without emitting pointers on write.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RPointersToElementsAttribute
    : Attribute, IPointersToElementsAttribute {
  public RPointersToElementsAttribute(IntegerType pointerType) {
    this.PointerType = pointerType;
  }

  public RPointersToElementsAttribute(Type pointerType) {
    this.PointerType = WireTypeConverter.ToIntegerTypeOrUndefined(pointerType);
  }

  public IntegerType PointerType { get; }
  public long? NullValue => null;
  public string? Base { get; set; }
  object? IPointersToElementsAttribute.BaseDeferred => null;
  object? IPointersToElementsAttribute.BaseLabel => null;
  public bool SelfRelative { get; set; }
  public bool FromEnd { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  bool IPointersToElementsAttribute.NullIfZeroResolved => false;
  public ulong AddressMask { get; set; }
  public string? Resolver { get; set; }
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="RPointersToElementsAttribute"/>
/// <typeparam name="T">Integer type used for each pointer entry.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsAttribute<T>()
    : RPointersToElementsAttribute(typeof(T));
#endif
