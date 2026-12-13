namespace schema.binary;

public interface IOffset {
  string? OffsetMemberName { get; }
  long? ConstOffset { get; }
  long? NullValue { get; }
  IChain<IAccessChainNode>? BaseChain { get; }
  bool SelfRelative { get; }
  IntegerType? OffsetMemberType { get; }
  uint BytesPerUnit { get; }
  bool FromEnd { get; }
  long OffsetBias { get; }
  long SubtractBase { get; }
  ulong AddressMask { get; }
}

public sealed record OffsetModel(
    string? OffsetMemberName,
    long? ConstOffset,
    long? NullValue,
    IChain<IAccessChainNode>? BaseChain,
    bool SelfRelative,
    IntegerType? OffsetMemberType = null,
    uint BytesPerUnit = 1,
    bool FromEnd = false,
    long OffsetBias = 0,
    long SubtractBase = 0,
    ulong AddressMask = 0) : IOffset;

public sealed record PointersToElementsModel(
    IntegerType PointerType,
    long? NullValue,
    bool IsReadOnly,
    IChain<IAccessChainNode>? BaseChain,
    string? BaseQueue,
    bool SelfRelative,
    uint BytesPerUnit = 1,
    bool FromEnd = false,
    long OffsetBias = 0,
    long SubtractBase = 0,
    ulong AddressMask = 0);

public sealed record ScopedToNextOffsetModel(
    string OffsetsMemberName,
    IntegerType OffsetElementIntegerType,
    string? EndOffsetMemberName,
    string? TotalSizeMemberName,
    int IncludedHeaderBytes,
    uint BytesPerUnit);
