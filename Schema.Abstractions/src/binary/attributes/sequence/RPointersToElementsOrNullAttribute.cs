using System;

namespace schema.binary.attributes;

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
  string? IPointersToElementsAttribute.BaseQueue => null;
  public bool SelfRelative { get; set; }
  public bool FromEnd { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long SubtractBase { get; set; }
  public ulong AddressMask { get; set; }
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsOrNullAttribute<T>(long nullValue = 0)
    : RPointersToElementsOrNullAttribute(typeof(T), nullValue);
#endif

