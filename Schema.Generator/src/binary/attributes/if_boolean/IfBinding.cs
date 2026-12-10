namespace schema.binary.attributes;

public interface IIfAttribute {
  IfSourceType SourceType { get; }
  SchemaIntegerType ImmediateBooleanType { get; }
  IMemberReference? OtherMember { get; }
}

/// <summary>
///   Bound form of <see cref="IfAttribute"/> and
///   <see cref="RIfAttribute"/>.
/// </summary>
public sealed record BoundIf(
    IfSourceType SourceType,
    SchemaIntegerType ImmediateBooleanType,
    IMemberReference? OtherMember) : IIfAttribute;

internal sealed class IfBinder : BAttributeBinder<IfAttribute> {
  protected override object Bind(IfAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundIf(IfSourceType.IMMEDIATE_VALUE,
                   attribute.ImmediateBooleanType,
                   null);
}

internal sealed class RIfBinder : BAttributeBinder<RIfAttribute> {
  protected override object Bind(RIfAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundIf(
        IfSourceType.OTHER_MEMBER,
        default,
        resolver.GetReadTimeOnlySourceRelativeToContainer(
            attribute.OtherMemberName));
}

