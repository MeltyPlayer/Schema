namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WSizeOfMemberInBytesAttribute"/>.</summary>
public sealed record BoundSizeOfMemberInBytes(
    IChain<IAccessChainNode> AccessChainToOtherMember);

internal sealed class WSizeOfMemberInBytesBinder
    : BAttributeBinder<WSizeOfMemberInBytesAttribute> {
  protected override object Bind(WSizeOfMemberInBytesAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSizeOfMemberInBytes(
        resolver.GetAccessChainRelativeToContainer(
            attribute.OtherMemberName,
            false,
            true));
}
