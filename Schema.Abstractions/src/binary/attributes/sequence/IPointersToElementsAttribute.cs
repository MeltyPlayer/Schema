namespace schema.binary.attributes;

public interface IPointersToElementsAttribute {
  IntegerType PointerType { get; }
  long? NullValue { get; }
  string? Base { get; }
  object? BaseDeferred { get; }
  object? BaseLabel { get; }
  bool SelfRelative { get; }
  bool FromEnd { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long PointerOrigin { get; }
  string? PointerOriginMember { get; }
  bool NullIfZeroResolved { get; }
  ulong AddressMask { get; }
  string? Resolver { get; }
}

