namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WSizeOfMemberInBytesAttribute"/>.</summary>
public sealed class BoundSizeOfMemberInBytes(
    IChain<IAccessChainNode> accessChainToOtherMember) {
  public IChain<IAccessChainNode> AccessChainToOtherMember { get; } =
    accessChainToOtherMember;
}

internal sealed class WSizeOfMemberInBytesBinder
    : BAttributeBinder<WSizeOfMemberInBytesAttribute> {
  protected override object Bind(WSizeOfMemberInBytesAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSizeOfMemberInBytes(
        resolver.GetAccessChainRelativeToContainer(
            attribute.OtherMemberName,
            false));
}

