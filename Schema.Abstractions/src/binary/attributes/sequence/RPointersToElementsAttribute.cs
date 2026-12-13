using System;

namespace schema.binary.attributes;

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
  string? IPointersToElementsAttribute.BaseQueue => null;
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RPointersToElementsAttribute<T>()
    : RPointersToElementsAttribute(typeof(T));
#endif
