namespace schema.binary.attributes;

/// <summary>Bound form of <see cref="AlignStartAttribute"/>.</summary>
public sealed class BoundAlignStart(
    AlignSourceType method,
    uint constAlign,
    IMemberReference? otherMember) {
  public AlignSourceType Method { get; } = method;
  public uint ConstAlign { get; } = constAlign;
  public IMemberReference? OtherMember { get; } = otherMember;
}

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

