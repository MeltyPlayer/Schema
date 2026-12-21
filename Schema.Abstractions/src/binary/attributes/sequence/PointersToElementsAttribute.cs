using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a sequence as a table of non-null pointers to each element.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class PointersToElementsAttribute
    : Attribute, IPointersToElementsAttribute {
  public PointersToElementsAttribute(IntegerType pointerType) {
    this.PointerType = pointerType;
  }

  public PointersToElementsAttribute(Type pointerType) {
    this.PointerType = WireTypeConverter.ToIntegerTypeOrUndefined(pointerType);
  }

  public IntegerType PointerType { get; }
  public long? NullValue => null;
  public string? Base { get; set; }
  public object? BaseDeferred { get; set; }
  public object? BaseLabel { get; set; }
  public bool SelfRelative { get; set; }
  bool IPointersToElementsAttribute.FromEnd => false;
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  bool IPointersToElementsAttribute.NullIfZeroResolved => false;
  ulong IPointersToElementsAttribute.AddressMask => 0;
  string? IPointersToElementsAttribute.Resolver => null;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="PointersToElementsAttribute"/>
/// <typeparam name="T">Integer type used for each pointer entry.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class PointersToElementsAttribute<T>()
    : PointersToElementsAttribute(typeof(T));
#endif
