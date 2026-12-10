namespace schema.binary.attributes;

public interface IPointersToElementsAttribute {
  SchemaIntegerType PointerType { get; }
  long? NullValue { get; }
}

