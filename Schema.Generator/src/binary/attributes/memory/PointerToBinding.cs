namespace schema.binary.attributes;

public interface IPointerToAttribute {
  IChain<IAccessChainNode> AccessChainToOtherMember { get; }
  long? NullValue { get; }
  IChain<IAccessChainNode>? AccessChainToBaseMember { get; }
  SchemaKeyModel BaseQueue { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long PointerOrigin { get; }
  bool TargetIsSequence { get; }
  string TargetSequenceLengthName { get; }
  SequenceType TargetSequenceType { get; }
  bool TargetElementIsNullable { get; }
}

/// <summary>
///   Bound form of <see cref="WPointerToAttribute"/> and
///   <see cref="WPointerToOrNullAttribute"/>.
/// </summary>
public sealed record BoundPointerTo(
    IChain<IAccessChainNode> AccessChainToOtherMember,
    long? NullValue,
    IChain<IAccessChainNode>? AccessChainToBaseMember,
    SchemaKeyModel BaseQueue,
    bool SelfRelative,
    uint BytesPerUnit = 1,
    long OffsetBias = 0,
    long PointerOrigin = 0,
    bool TargetIsSequence = false,
    string TargetSequenceLengthName = "",
    SequenceType TargetSequenceType = default,
    bool TargetElementIsNullable = false) : IPointerToAttribute;
