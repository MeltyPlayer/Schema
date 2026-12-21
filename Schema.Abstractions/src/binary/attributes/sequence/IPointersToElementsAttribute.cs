namespace schema.binary.attributes;

public interface IPointersToElementsAttribute {
  IntegerType PointerType { get; }
  long? NullValue { get; }
  string? Base { get; }
  string? BaseQueue { get; }
  bool SelfRelative { get; }
  bool FromEnd { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long PointerOrigin { get; }
  ulong AddressMask { get; }
  string? Resolver { get; }
}

