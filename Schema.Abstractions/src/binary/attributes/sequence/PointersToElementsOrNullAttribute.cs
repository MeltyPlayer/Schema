using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a sequence as a table of nullable pointers to each element, treating <c>nullValue</c> as <see langword="null"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class PointersToElementsOrNullAttribute
    : Attribute, IPointersToElementsAttribute {
  public PointersToElementsOrNullAttribute(
      IntegerType pointerType,
      long nullValue = 0) {
    this.PointerType = pointerType;
    this.NullValue = nullValue;
  }

  public PointersToElementsOrNullAttribute(
      Type pointerType,
      long nullValue = 0) {
    this.PointerType = WireTypeConverter.ToIntegerTypeOrUndefined(pointerType);
    this.NullValue = nullValue;
  }

  public IntegerType PointerType { get; }
  public long? NullValue { get; }
  public string? Base { get; set; }
  public object? BaseDeferred { get; set; }
  public object? BaseLabel { get; set; }
  public bool SelfRelative { get; set; }
  bool IPointersToElementsAttribute.FromEnd => false;
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  public bool NullIfZeroResolved { get; set; }
  ulong IPointersToElementsAttribute.AddressMask => 0;
  string? IPointersToElementsAttribute.Resolver => null;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="PointersToElementsOrNullAttribute"/>
/// <typeparam name="T">Integer type used for each pointer entry.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class PointersToElementsOrNullAttribute<T>(long nullValue = 0)
    : PointersToElementsOrNullAttribute(typeof(T), nullValue);
#endif

