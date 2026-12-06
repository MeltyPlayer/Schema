namespace schema.binary.attributes;

public interface IIfBooleanAttribute {
  IfBooleanSourceType SourceType { get; }
  SchemaIntegerType ImmediateBooleanType { get; }
  IMemberReference? OtherMember { get; }
}

/// <summary>
///   Bound form of <see cref="IfBooleanAttribute"/> and
///   <see cref="RIfBooleanAttribute"/>.
/// </summary>
public sealed class BoundIfBoolean(
    IfBooleanSourceType sourceType,
    SchemaIntegerType immediateBooleanType,
    IMemberReference? otherMember) : IIfBooleanAttribute {
  public IfBooleanSourceType SourceType { get; } = sourceType;
  public SchemaIntegerType ImmediateBooleanType { get; } = immediateBooleanType;
  public IMemberReference? OtherMember { get; } = otherMember;
}

internal sealed class IfBooleanBinder : BAttributeBinder<IfBooleanAttribute> {
  protected override object Bind(IfBooleanAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundIfBoolean(IfBooleanSourceType.IMMEDIATE_VALUE,
                          attribute.ImmediateBooleanType,
                          null);
}

internal sealed class RIfBooleanBinder : BAttributeBinder<RIfBooleanAttribute> {
  protected override object Bind(RIfBooleanAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundIfBoolean(
        IfBooleanSourceType.OTHER_MEMBER,
        default,
        resolver.GetReadTimeOnlySourceRelativeToContainer(
            attribute.OtherMemberName));
}

