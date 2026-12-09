namespace schema.binary.attributes;

public interface IAtPositionAttribute {
  string? OffsetName { get; }
  long? ConstOffset { get; }
  long? NullValue { get; }
}