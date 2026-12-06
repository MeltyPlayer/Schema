namespace schema.binary.attributes;

internal sealed class NullTerminatedStringBinder
    : BAttributeBinder<NullTerminatedStringAttribute> {
  protected override object? Bind(NullTerminatedStringAttribute attribute,
                                  MemberReferenceResolver resolver) {
    resolver.AssertAttachedMemberIs<string>();
    return null;
  }
}

