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
  IChain<IAccessChainNode>? PointerOriginMemberChain { get; }
  bool NullIfZeroResolved { get; }
  bool HasConflictingOrigin { get; }
  bool HasInvalidOriginMember { get; }
  bool IsReadNewParentOriginError { get; }
  ulong AddressMask { get; }
  bool OffsetMemberIsSequence { get; }
  SequenceType OffsetSequenceType { get; }
  IChain<IAccessChainNode>? ResolverChain { get; }
  string? ResolverAddressTypeQualifiedName { get; }
  IChain<IAccessChainNode>? IndexChain { get; }
  string? IndexRawName { get; }
  bool IndexIsUInt64 { get; }
  uint StrideBytes { get; }
  bool IsInvalidIndexTarget { get; }
  bool HasStrideWithoutIndex { get; }
  bool HasIndexOnSequenceOffset { get; }
  bool IsUnableToInferStride { get; }
  bool IsReadNewParentIndexError { get; }
  bool HasIndexedRAtPointerOnConvertible { get; }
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
    string? ResolverAddressTypeQualifiedName = null,
    IChain<IAccessChainNode>? IndexChain = null,
    string? IndexRawName = null,
    bool IndexIsUInt64 = false,
    uint StrideBytes = 0,
    bool IsInvalidIndexTarget = false,
    bool HasStrideWithoutIndex = false,
    bool HasIndexOnSequenceOffset = false,
    bool IsUnableToInferStride = false,
    bool IsReadNewParentIndexError = false,
    bool HasIndexedRAtPointerOnConvertible = false,
    IChain<IAccessChainNode>? PointerOriginMemberChain = null,
    bool NullIfZeroResolved = false,
    bool HasConflictingOrigin = false,
    bool HasInvalidOriginMember = false,
    bool IsReadNewParentOriginError = false) : IOffset;

public sealed record PointersToElementsModel(
    IntegerType PointerType,
    long? NullValue,
    bool IsReadOnly,
    IChain<IAccessChainNode>? BaseChain,
    SchemaKeyModel BaseDeferred,
    SchemaKeyModel BaseLabel,
    bool SelfRelative,
    uint BytesPerUnit = 1,
    bool FromEnd = false,
    long OffsetBias = 0,
    long PointerOrigin = 0,
    ulong AddressMask = 0,
    IChain<IAccessChainNode>? ResolverChain = null,
    string? ResolverAddressTypeQualifiedName = null,
    IChain<IAccessChainNode>? PointerOriginMemberChain = null,
    bool NullIfZeroResolved = false,
    bool HasConflictingOrigin = false,
    bool HasInvalidOriginMember = false,
    bool IsReadNewParentOriginError = false);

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

public sealed record NextOffsetModel(
    string NextOffsetMemberName,
    IntegerType NextOffsetIntegerType,
    string NextOffsetAccessorName,
    long NullValue = 0,
    IChain<IAccessChainNode>? BaseChain = null,
    bool SelfRelative = false,
    bool FromEnd = false,
    uint BytesPerUnit = 1,
    long OffsetBias = 0,
    long PointerOrigin = 0,
    ulong AddressMask = 0);
