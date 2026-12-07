namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="AlignStartAttribute"/>.</summary>
public sealed record BoundAlignStart(
    AlignSourceType Method,
    uint ConstAlign,
    IMemberReference? OtherMember);

internal sealed class AlignStartBinder
    : BAttributeBinder<AlignStartAttribute> {
  protected override object Bind(AlignStartAttribute attribute,
                                 MemberReferenceResolver resolver) {
    var otherMember = attribute.OtherMemberName != null
        ? resolver.GetOtherMemberRelativeToContainer(attribute.OtherMemberName)
        : null;
    return new BoundAlignStart(attribute.Method,
                               attribute.ConstAlign,
                               otherMember);
  }
}
