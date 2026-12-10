namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WSizeOfMemberAttribute"/>.</summary>
public sealed record BoundSizeOfMember(
    IChain<IAccessChainNode> AccessChainToOtherMember);

internal sealed class WSizeOfMemberBinder
    : BAttributeBinder<WSizeOfMemberAttribute> {
  protected override object Bind(WSizeOfMemberAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSizeOfMember(
        resolver.GetAccessChainRelativeToContainer(
            attribute.OtherMemberName,
            false,
            true));
}

