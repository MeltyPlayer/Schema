namespace schema.binary.attributes;

public interface IPointerToAttribute {
  IChain<IAccessChainNode> AccessChainToOtherMember { get; }
  long? NullValue { get; }
}

/// <summary>
///   Bound form of <see cref="WPointerToAttribute"/> and
///   <see cref="WPointerToOrNullAttribute"/>.
/// </summary>
public sealed class BoundPointerTo(
    IChain<IAccessChainNode> accessChainToOtherMember,
    long? nullValue) : IPointerToAttribute {
  public IChain<IAccessChainNode> AccessChainToOtherMember { get; } =
    accessChainToOtherMember;

  public long? NullValue { get; } = nullValue;
}

internal sealed class WPointerToBinder
    : BAttributeBinder<WPointerToAttribute> {
  protected override object Bind(WPointerToAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundPointerTo(
        resolver.GetAccessChainRelativeToContainer(
            attribute.OtherMemberName,
            false),
        null);
}

internal sealed class WPointerToOrNullBinder
    : BAttributeBinder<WPointerToOrNullAttribute> {
  protected override object Bind(WPointerToOrNullAttribute attribute,
                                 MemberReferenceResolver resolver)
    => new BoundPointerTo(
        resolver.GetAccessChainRelativeToContainer(
            attribute.OtherMemberName,
            false),
        attribute.NullValue);
}

