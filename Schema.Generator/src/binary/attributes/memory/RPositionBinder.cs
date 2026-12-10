namespace schema.binary.attributes;

internal sealed class RPositionBinder
    : BAttributeBinder<RPositionAttribute> {
  protected override object? Bind(RPositionAttribute attribute,
                                  MemberReferenceResolver resolver) {
    resolver.AssertAttachedMemberIs<long>();
    return null;
  }
}

