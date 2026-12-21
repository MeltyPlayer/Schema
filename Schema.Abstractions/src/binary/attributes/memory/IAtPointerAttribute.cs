namespace schema.binary.attributes;

public interface IAtPointerAttribute {
  string? OffsetName { get; }
  long? ConstOffset { get; }
  long? NullValue { get; }
  string? Base { get; }
  bool SelfRelative { get; }
  bool FromEnd { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long PointerOrigin { get; }
  string? PointerOriginMember { get; }
  bool NullIfZeroResolved { get; }
  ulong AddressMask { get; }
  string? Resolver { get; }
  string? Index { get; }
  uint Stride { get; }
}