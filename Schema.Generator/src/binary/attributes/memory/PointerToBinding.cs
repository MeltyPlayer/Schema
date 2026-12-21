namespace schema.binary.attributes;

public interface IPointerToAttribute {
  IChain<IAccessChainNode> AccessChainToOtherMember { get; }
  long? NullValue { get; }
  IChain<IAccessChainNode>? AccessChainToBaseMember { get; }
  SchemaKeyModel BaseDeferred { get; }
  SchemaKeyModel BaseLabel { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long PointerOrigin { get; }
  IChain<IAccessChainNode>? PointerOriginMemberChain { get; }
  bool NullWhenEmpty { get; }
  IChain<IAccessChainNode>? NullWhenChain { get; }
  IChain<IAccessChainNode>? NullIfNotChain { get; }
  bool TargetIsSequence { get; }
  string TargetSequenceLengthName { get; }
  SequenceType TargetSequenceType { get; }
  bool TargetElementIsNullable { get; }
  bool TargetIsString { get; }
  bool TargetElementIsSequenceOrString { get; }
  string TargetElementLengthName { get; }
  bool HasConflictingOrigin { get; }
  bool HasInvalidOriginMember { get; }
  bool HasInvalidNullWhen { get; }
  bool HasInvalidNullIfNot { get; }
  bool HasNullWhenEmptyTargetError { get; }
}

/// <summary>
///   Bound form of <see cref="WPointerToAttribute"/> and
///   <see cref="WPointerToOrNullAttribute"/>.
/// </summary>
public sealed record BoundPointerTo(
    IChain<IAccessChainNode> AccessChainToOtherMember,
    long? NullValue,
    IChain<IAccessChainNode>? AccessChainToBaseMember,
    SchemaKeyModel BaseDeferred,
    SchemaKeyModel BaseLabel,
    bool SelfRelative,
    uint BytesPerUnit = 1,
    long OffsetBias = 0,
    long PointerOrigin = 0,
    IChain<IAccessChainNode>? PointerOriginMemberChain = null,
    bool NullWhenEmpty = false,
    IChain<IAccessChainNode>? NullWhenChain = null,
    IChain<IAccessChainNode>? NullIfNotChain = null,
    bool TargetIsSequence = false,
    string TargetSequenceLengthName = "",
    SequenceType TargetSequenceType = default,
    bool TargetElementIsNullable = false,
    bool TargetIsString = false,
    bool TargetElementIsSequenceOrString = false,
    string TargetElementLengthName = "",
    bool HasConflictingOrigin = false,
    bool HasInvalidOriginMember = false,
    bool HasInvalidNullWhen = false,
    bool HasInvalidNullIfNot = false,
    bool HasNullWhenEmptyTargetError = false) : IPointerToAttribute;

public enum KeyedPointerTargetKind {
  LABEL,
  DEFERRED,
}

/// <summary>
///   Bound form of <see cref="WPointerToLabelAttribute"/>,
///   <see cref="WPointerToLabelOrNullAttribute"/>,
///   <see cref="WPointerToDeferredAttribute"/>, and
///   <see cref="WPointerToDeferredOrNullAttribute"/>.
/// </summary>
public sealed record BoundKeyedPointer(
    KeyedPointerTargetKind TargetKind,
    SchemaKeyModel TargetKey,
    long? NullValue,
    IChain<IAccessChainNode>? AccessChainToBaseMember,
    SchemaKeyModel BaseDeferred,
    SchemaKeyModel BaseLabel,
    bool SelfRelative,
    uint BytesPerUnit = 1,
    long OffsetBias = 0,
    long PointerOrigin = 0,
    IChain<IAccessChainNode>? PointerOriginMemberChain = null,
    bool NullWhenEmpty = false,
    IChain<IAccessChainNode>? NullWhenChain = null,
    IChain<IAccessChainNode>? NullIfNotChain = null,
    bool HasInvalidTargetKey = false,
    bool HasConflictingOrigin = false,
    bool HasInvalidOriginMember = false,
    bool HasInvalidNullWhen = false,
    bool HasInvalidNullIfNot = false,
    bool HasMultipleKeyedPointers = false);
