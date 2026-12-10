namespace schema.binary.attributes;

public interface ISequenceLengthAttribute {
  SequenceLengthType Method { get; }
  SchemaIntegerType LengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="SequenceLengthAttribute"/> and
///   <see cref="RSequenceLengthAttribute"/>.
/// </summary>
public sealed record BoundSequenceLength(
    SequenceLengthType Method,
    SchemaIntegerType LengthType,
    IMemberReference? OtherMember,
    uint ConstLength) : ISequenceLengthAttribute;

internal sealed class SequenceLengthBinder
    : BAttributeBinder<SequenceLengthAttribute> {
  protected override object Bind(SequenceLengthAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSequenceLength(attribute.Method,
                               attribute.LengthType,
                               null,
                               attribute.ConstLength);
}

internal sealed class RSequenceLengthBinder
    : BAttributeBinder<RSequenceLengthAttribute> {
  protected override object Bind(RSequenceLengthAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSequenceLength(
        SequenceLengthType.OTHER_MEMBER,
        default,
        resolver.GetReadTimeOnlySourceRelativeToContainer(
            attribute.OtherMemberName),
        default);
}

