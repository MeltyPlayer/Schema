namespace schema.binary.attributes;

public interface ISubreadSizeSourceAttribute {
  SubreadSizeSourceType Method { get; }
  SchemaIntegerType SizeType { get; }
  uint ConstSize { get; }
  IMemberReference? OtherMember { get; }
  int SizeOffset { get; }
}

/// <summary>
///   Bound form of <see cref="SubreadSizeSourceAttribute"/> and
///   <see cref="RSubreadSizeSourceAttribute"/>.
/// </summary>
public sealed record BoundSubreadSizeSource(
    SubreadSizeSourceType Method,
    SchemaIntegerType SizeType,
    uint ConstSize,
    IMemberReference? OtherMember,
    int SizeOffset) : ISubreadSizeSourceAttribute;

internal sealed class SubreadSizeSourceBinder
    : BAttributeBinder<SubreadSizeSourceAttribute> {
  protected override object Bind(SubreadSizeSourceAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSubreadSizeSource(
        attribute.Method,
        attribute.SizeType,
        attribute.ConstSize,
        null,
        attribute.SizeOffset);
}

internal sealed class RSubreadSizeSourceBinder
    : BAttributeBinder<RSubreadSizeSourceAttribute> {
  protected override object Bind(RSubreadSizeSourceAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSubreadSizeSource(
        attribute.Method,
        default,
        default,
        resolver.GetOtherMemberRelativeToContainer(attribute.OtherMemberName),
        attribute.SizeOffset);
}

