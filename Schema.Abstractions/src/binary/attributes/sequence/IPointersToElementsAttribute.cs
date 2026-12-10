namespace schema.binary.attributes;

public interface IPointersToElementsAttribute {
  SchemaIntegerType PointerType { get; }
  long? NullValue { get; }
  string? Base { get; }
  string? BaseSection { get; }
  bool SelfRelative { get; }
}

