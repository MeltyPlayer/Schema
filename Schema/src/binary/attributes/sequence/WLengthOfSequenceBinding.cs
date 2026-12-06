namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WLengthOfSequenceAttribute"/>.</summary>
public sealed class BoundLengthOfSequence(IMemberReference otherMember) {
  public IMemberReference OtherMember { get; } = otherMember;
}

internal sealed class WLengthOfSequenceBinder
    : BAttributeBinder<WLengthOfSequenceAttribute> {
  protected override object Bind(WLengthOfSequenceAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundLengthOfSequence(
        resolver.GetMemberRelativeToContainer(attribute.OtherMemberName));
}

