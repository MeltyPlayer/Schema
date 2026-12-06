namespace schema.binary.attributes;

internal sealed class StringEncodingBinder
    : BAttributeBinder<StringEncodingAttribute> {
  protected override object? Bind(StringEncodingAttribute attribute,
                                  MemberReferenceResolver resolver) {
    resolver.AssertAttachedMemberIs<string>();
    return null;
  }
}

