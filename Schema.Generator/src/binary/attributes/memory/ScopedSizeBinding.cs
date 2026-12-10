namespace schema.binary.attributes;

public interface IScopedSizeAttribute {
  ScopedSizeType Method { get; }
  SchemaIntegerType SizeType { get; }
  uint ConstSize { get; }
  IMemberReference? OtherMember { get; }
  int SizeOffset { get; }
}

/// <summary>
///   Bound form of <see cref="ScopedSizeAttribute"/> and
///   <see cref="RScopedSizeAttribute"/>.
/// </summary>
public sealed record BoundScopedSize(
    ScopedSizeType Method,
    SchemaIntegerType SizeType,
    uint ConstSize,
    IMemberReference? OtherMember,
    int SizeOffset) : IScopedSizeAttribute;

internal sealed class ScopedSizeBinder
    : BAttributeBinder<ScopedSizeAttribute> {
  protected override object Bind(ScopedSizeAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundScopedSize(
        attribute.Method,
        attribute.SizeType,
        attribute.ConstSize,
        null,
        attribute.SizeOffset);
}

internal sealed class RScopedSizeBinder
    : BAttributeBinder<RScopedSizeAttribute> {
  protected override object Bind(RScopedSizeAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundScopedSize(
        attribute.Method,
        default,
        default,
        resolver.GetOtherMemberRelativeToContainer(attribute.OtherMemberName),
        attribute.SizeOffset);
}

