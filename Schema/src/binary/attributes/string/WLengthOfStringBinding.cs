namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WLengthOfStringAttribute"/>.</summary>
public sealed class BoundLengthOfString(IMemberReference<string> otherMember) {
  public IMemberReference<string> OtherMember { get; } = otherMember;
}

internal sealed class WLengthOfStringBinder
    : BAttributeBinder<WLengthOfStringAttribute> {
  protected override object Bind(WLengthOfStringAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundLengthOfString(
        resolver.GetMemberRelativeToContainer<string>(
            attribute.OtherMemberName));
}

