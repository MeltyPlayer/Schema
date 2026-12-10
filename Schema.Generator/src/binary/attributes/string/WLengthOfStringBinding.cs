namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WLengthOfStringAttribute"/>.</summary>
public sealed record BoundLengthOfString(IMemberReference<string> OtherMember);

internal sealed class WLengthOfStringBinder
    : BAttributeBinder<WLengthOfStringAttribute> {
  protected override object Bind(WLengthOfStringAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundLengthOfString(
        resolver.GetWriteTargetRelativeToContainer<string>(
            attribute.OtherMemberName));
}
