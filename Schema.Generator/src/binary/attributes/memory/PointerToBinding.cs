namespace schema.binary.attributes;

public interface IPointerToAttribute {
  IChain<IAccessChainNode> AccessChainToOtherMember { get; }
  long? NullValue { get; }
  IChain<IAccessChainNode>? AccessChainToBaseMember { get; }
  string? BaseQueue { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long SubtractBase { get; }
}

/// <summary>
///   Bound form of <see cref="WPointerToAttribute"/> and
///   <see cref="WPointerToOrNullAttribute"/>.
/// </summary>
public sealed record BoundPointerTo(
    IChain<IAccessChainNode> AccessChainToOtherMember,
    long? NullValue,
    IChain<IAccessChainNode>? AccessChainToBaseMember,
    string? BaseQueue,
    bool SelfRelative,
    uint BytesPerUnit = 1,
    long OffsetBias = 0,
    long SubtractBase = 0) : IPointerToAttribute;
