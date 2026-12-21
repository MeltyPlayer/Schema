using schema.util.generators;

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
  long PointerOrigin { get; }
  ulong AddressMask { get; }
  bool OffsetMemberIsSequence { get; }
  SequenceType OffsetSequenceType { get; }
  IChain<IAccessChainNode>? ResolverChain { get; }
  string? ResolverAddressTypeQualifiedName { get; }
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
    long PointerOrigin = 0,
    ulong AddressMask = 0,
    bool OffsetMemberIsSequence = false,
    SequenceType OffsetSequenceType = default,
    IChain<IAccessChainNode>? ResolverChain = null,
    string? ResolverAddressTypeQualifiedName = null) : IOffset;

public sealed record PointersToElementsModel(
    IntegerType PointerType,
    long? NullValue,
    bool IsReadOnly,
    IChain<IAccessChainNode>? BaseChain,
    SchemaKeyModel BaseQueue,
    bool SelfRelative,
    uint BytesPerUnit = 1,
    bool FromEnd = false,
    long OffsetBias = 0,
    long PointerOrigin = 0,
    ulong AddressMask = 0,
    IChain<IAccessChainNode>? ResolverChain = null,
    string? ResolverAddressTypeQualifiedName = null);

public readonly record struct SiblingOffsetRef(
    string MemberName,
    bool IsSequence,
    SequenceType SequenceKind,
    bool IsValid);

public sealed record ScopedToNextOffsetModel(
    string OffsetsMemberName,
    IntegerType OffsetElementIntegerType,
    string? EndOffsetMemberName,
    string? TotalSizeMemberName,
    int IncludedHeaderBytes,
    uint BytesPerUnit,
    bool SkipZero = false,
    EquatableArray<SiblingOffsetRef> SiblingOffsets = default,
    SequenceType OffsetsSequenceKind = SequenceType.MUTABLE_ARRAY);
