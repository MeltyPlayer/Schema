namespace schema.binary.attributes;

public interface IPointerToElementsAttribute {
  SchemaIntegerType PointerType { get; }
  long? NullValue { get; }
}

