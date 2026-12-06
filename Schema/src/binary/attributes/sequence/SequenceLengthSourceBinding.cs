namespace schema.binary.attributes;

public interface ISequenceLengthSourceAttribute {
  SequenceLengthSourceType Method { get; }
  SchemaIntegerType LengthType { get; }
  IMemberReference? OtherMember { get; }
  uint ConstLength { get; }
}

/// <summary>
///   Bound form of <see cref="SequenceLengthSourceAttribute"/> and
///   <see cref="RSequenceLengthSourceAttribute"/>.
/// </summary>
public sealed class BoundSequenceLengthSource(
    SequenceLengthSourceType method,
    SchemaIntegerType lengthType,
    IMemberReference? otherMember,
    uint constLength) : ISequenceLengthSourceAttribute {
  public SequenceLengthSourceType Method { get; } = method;
  public SchemaIntegerType LengthType { get; } = lengthType;
  public IMemberReference? OtherMember { get; } = otherMember;
  public uint ConstLength { get; } = constLength;
}

internal sealed class SequenceLengthSourceBinder
    : BAttributeBinder<SequenceLengthSourceAttribute> {
  protected override object Bind(SequenceLengthSourceAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSequenceLengthSource(attribute.Method,
                                     attribute.LengthType,
                                     null,
                                     attribute.ConstLength);
}

internal sealed class RSequenceLengthSourceBinder
    : BAttributeBinder<RSequenceLengthSourceAttribute> {
  protected override object Bind(RSequenceLengthSourceAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundSequenceLengthSource(
        SequenceLengthSourceType.OTHER_MEMBER,
        default,
        resolver.GetReadTimeOnlySourceRelativeToContainer(
            attribute.OtherMemberName),
        default);
}

