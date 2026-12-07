namespace schema.binary.attributes;

public interface IStringLengthSourceAttribute {
  StringLengthSourceType Method { get; }
  SchemaIntegerType ImmediateLengthType { get; }
  IMemberReference? OtherMember { get; }
  int ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="StringLengthSourceAttribute"/> and
///   <see cref="RStringLengthSourceAttribute"/>.
/// </summary>
public sealed record BoundStringLengthSource(
    StringLengthSourceType Method,
    SchemaIntegerType ImmediateLengthType,
    IMemberReference? OtherMember,
    int ConstLength) : IStringLengthSourceAttribute;

internal sealed class StringLengthSourceBinder
    : BAttributeBinder<StringLengthSourceAttribute> {
  protected override object Bind(StringLengthSourceAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundStringLengthSource(attribute.Method,
                                   attribute.ImmediateLengthType,
                                   null,
                                   attribute.ConstLength);
}

internal sealed class RStringLengthSourceBinder
    : BAttributeBinder<RStringLengthSourceAttribute> {
  protected override object Bind(RStringLengthSourceAttribute attribute,
                                 MemberReferenceResolver resolver) {
    resolver.AssertAttachedMemberIs<string>();
    return new BoundStringLengthSource(
        StringLengthSourceType.OTHER_MEMBER,
        default,
        resolver.GetReadTimeOnlySourceRelativeToContainer(
            attribute.OtherMemberName),
        default);
  }
}
