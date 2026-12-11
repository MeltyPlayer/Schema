namespace schema.binary.attributes;

public interface IPointersToElementsAttribute {
  SchemaIntegerType PointerType { get; }
  long? NullValue { get; }
  string? Base { get; }
  string? BaseQueue { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
}

