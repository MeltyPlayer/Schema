namespace schema.binary.attributes;

internal sealed class NullTerminatedBinder
    : BAttributeBinder<NullTerminatedAttribute> {
  protected override object? Bind(NullTerminatedAttribute attribute,
                                  MemberReferenceResolver resolver)
    => null;
}

