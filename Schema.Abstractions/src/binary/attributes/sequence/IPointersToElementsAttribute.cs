namespace schema.binary.attributes;

public interface IPointersToElementsAttribute {
  IntegerType PointerType { get; }
  long? NullValue { get; }
  string? Base { get; }
  string? BaseQueue { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
}

