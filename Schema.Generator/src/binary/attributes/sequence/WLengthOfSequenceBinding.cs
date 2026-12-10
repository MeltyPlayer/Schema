namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="WLengthOfSequenceAttribute"/>.</summary>
public sealed record BoundLengthOfSequence(IMemberReference OtherMember);

internal sealed class WLengthOfSequenceBinder
    : BAttributeBinder<WLengthOfSequenceAttribute> {
  protected override object Bind(WLengthOfSequenceAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundLengthOfSequence(
        resolver.GetWriteTargetRelativeToContainer(attribute.OtherMemberName));
}
