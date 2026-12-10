namespace schema.binary.attributes;

public interface IStringLengthAttribute {
  StringLengthType Method { get; }
  SchemaIntegerType ImmediateLengthType { get; }
  IMemberReference? OtherMember { get; }
  int ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="StringLengthAttribute"/> and
///   <see cref="RStringLengthAttribute"/>.
/// </summary>
public sealed record BoundStringLength(
    StringLengthType Method,
    SchemaIntegerType ImmediateLengthType,
    IMemberReference? OtherMember,
    int ConstLength) : IStringLengthAttribute;

internal sealed class StringLengthBinder
    : BAttributeBinder<StringLengthAttribute> {
  protected override object Bind(StringLengthAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundStringLength(attribute.Method,
                             attribute.ImmediateLengthType,
                             null,
                             attribute.ConstLength);
}

internal sealed class RStringLengthBinder
    : BAttributeBinder<RStringLengthAttribute> {
  protected override object Bind(RStringLengthAttribute attribute,
                                 MemberReferenceResolver resolver) {
    resolver.AssertAttachedMemberIs<string>();
    return new BoundStringLength(
        StringLengthType.OTHER_MEMBER,
        default,
        resolver.GetReadTimeOnlySourceRelativeToContainer(
            attribute.OtherMemberName),
        default);
  }
}

