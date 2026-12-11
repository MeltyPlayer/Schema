namespace schema.binary.attributes;

public interface IAtPointerAttribute {
  string? OffsetName { get; }
  long? ConstOffset { get; }
  long? NullValue { get; }
  string? Base { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
}