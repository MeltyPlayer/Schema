namespace schema.binary;

public interface IOffset {
  string? OffsetMemberName { get; }
  long? ConstOffset { get; }
  long? NullValue { get; }
  IChain<IAccessChainNode>? BaseChain { get; }
  bool SelfRelative { get; }
  SchemaIntegerType? OffsetMemberType { get; }
}

public sealed record OffsetModel(
    string? OffsetMemberName,
    long? ConstOffset,
    long? NullValue,
    IChain<IAccessChainNode>? BaseChain,
    bool SelfRelative,
    SchemaIntegerType? OffsetMemberType = null) : IOffset;

public sealed record PointersToElementsModel(
    SchemaIntegerType PointerType,
    long? NullValue,
    bool IsReadOnly,
    IChain<IAccessChainNode>? BaseChain,
    string? BaseQueue,
    bool SelfRelative);
