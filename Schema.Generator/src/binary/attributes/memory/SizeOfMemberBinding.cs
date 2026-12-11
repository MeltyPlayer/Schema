namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WSizeOfMemberAttribute"/>.</summary>
public sealed record BoundSizeOfMember(
    IChain<IAccessChainNode> AccessChainToOtherMember,
    uint BytesPerUnit = 1,
    int IncludedHeaderBytes = 0);

