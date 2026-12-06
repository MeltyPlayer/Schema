namespace schema.binary.attributes;

internal sealed class RPositionRelativeToStreamBinder
    : BAttributeBinder<RPositionRelativeToStreamAttribute> {
  protected override object? Bind(RPositionRelativeToStreamAttribute attribute,
                                  MemberReferenceResolver resolver) {
    resolver.AssertAttachedMemberIs<long>();
    return null;
  }
}

