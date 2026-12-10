namespace schema.binary.attributes;

public interface IPointerToAttribute {
  IChain<IAccessChainNode> AccessChainToOtherMember { get; }
  long? NullValue { get; }
  IChain<IAccessChainNode>? AccessChainToBaseMember { get; }
  string? BaseSection { get; }
  bool SelfRelative { get; }
}

/// <summary>
///   Bound form of <see cref="WPointerToAttribute"/> and
///   <see cref="WPointerToOrNullAttribute"/>.
/// </summary>
public sealed record BoundPointerTo(
    IChain<IAccessChainNode> AccessChainToOtherMember,
    long? NullValue,
    IChain<IAccessChainNode>? AccessChainToBaseMember,
    string? BaseSection,
    bool SelfRelative) : IPointerToAttribute;

internal sealed class WPointerToBinder
    : BAttributeBinder<WPointerToAttribute> {
  protected override object Bind(WPointerToAttribute attribute,
                                 MemberReferenceResolver resolver)
    => BoundPointerToFactory.Create(attribute, resolver);
}

internal sealed class WPointerToOrNullBinder
    : BAttributeBinder<WPointerToOrNullAttribute> {
  protected override object Bind(WPointerToOrNullAttribute attribute,
                                 MemberReferenceResolver resolver)
    => BoundPointerToFactory.Create(attribute, resolver);
}

internal static class BoundPointerToFactory {
  public static BoundPointerTo Create(IWPointerToAttribute attribute,
                                      MemberReferenceResolver resolver) {
    var accessChain = resolver.GetAccessChainRelativeToContainer(
        attribute.OtherMemberName,
        false,
        true);

    IChain<IAccessChainNode>? baseChain = null;
    if (!string.IsNullOrWhiteSpace(attribute.Base)) {
      baseChain = resolver.GetAccessChainRelativeToContainer(
          attribute.Base!,
          false,
          true);
    }

    var baseSection = string.IsNullOrWhiteSpace(attribute.BaseSection)
        ? null
        : attribute.BaseSection;

    return new BoundPointerTo(
        accessChain,
        attribute.NullValue,
        baseChain,
        baseSection,
        attribute.SelfRelative);
  }
}
