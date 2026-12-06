using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.asserts;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.binary.attributes;

/// <summary>
///   Resolves member names that were passed into schema attributes, relative
///   to the container of the member that the attribute is attached to.
///
///   <para>
///     This used to live on the attributes themselves (BMemberAttribute), but
///     was moved to the generator so that the attributes don't need to depend
///     on Roslyn.
///   </para>
/// </summary>
internal sealed class MemberReferenceResolver {
  private static readonly TypeInfoParser parser_ = new();

  private readonly IDiagnosticReporter diagnosticReporter_;
  private readonly IBetterSymbol<INamedTypeSymbol> containerTypeSymbol_;
  private readonly ITypeInfo containerTypeInfo_;
  private readonly string attachedMemberName_;

  public MemberReferenceResolver(
      IDiagnosticReporter diagnosticReporter,
      IBetterSymbol<INamedTypeSymbol> containerTypeSymbol,
      string attachedMemberName) {
    this.diagnosticReporter_ = diagnosticReporter;
    this.containerTypeSymbol_ = containerTypeSymbol;
    this.containerTypeInfo_ =
        parser_.AssertParseType(containerTypeSymbol.TypedSymbol);
    this.attachedMemberName_ = attachedMemberName;
  }

  /// <summary>
  ///   Asserts that the member the attribute is attached to is of type
  ///   <typeparamref name="T"/>.
  /// </summary>
  public IMemberReference<T> AssertAttachedMemberIs<T>()
    => this.GetMemberRelativeToContainer<T>(this.attachedMemberName_);

  public IMemberReference GetMemberRelativeToContainer(string memberName) {
    SymbolTypeUtil.GetMemberInContainer(
        this.containerTypeSymbol_,
        memberName,
        out var memberSymbol,
        out var memberTypeSymbol,
        out var memberTypeInfo);

    return new MemberReference(memberName,
                               this.containerTypeInfo_,
                               memberSymbol,
                               memberTypeSymbol,
                               memberTypeInfo);
  }

  public IMemberReference<T> GetMemberRelativeToContainer<T>(
      string memberName) {
    SymbolTypeUtil.GetMemberInContainer(
        this.containerTypeSymbol_,
        memberName,
        out var memberSymbol,
        out var memberTypeSymbol,
        out var memberTypeInfo);

    if (!memberTypeInfo.TypeSymbol.Implements<T>()) {
      Asserts.Fail(
          $"Type of member, {memberTypeInfo.TypeSymbol}, does not match expected type: {typeof(T)}");
    }

    return new MemberReference<T>(memberName,
                                  this.containerTypeInfo_,
                                  memberSymbol,
                                  memberTypeSymbol,
                                  memberTypeInfo);
  }

  public IMemberReference GetOtherMemberRelativeToContainer(
      string otherMemberName) {
    SymbolTypeUtil.GetMemberRelativeToAnother(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberName,
        this.attachedMemberName_,
        true,
        out var memberSymbol,
        out var memberTypeSymbol,
        out var memberTypeInfo);

    return new MemberReference(otherMemberName,
                               this.containerTypeInfo_,
                               memberSymbol,
                               memberTypeSymbol,
                               memberTypeInfo);
  }

  public IChain<IAccessChainNode> GetAccessChainRelativeToContainer(
      string otherMemberPath,
      bool assertOrder)
    => AccessChainUtil.GetAccessChainForRelativeMember(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberPath,
        this.attachedMemberName_,
        assertOrder);

  public IMemberReference GetReadTimeOnlySourceRelativeToContainer(
      string otherMemberName) {
    var source = this.GetOtherMemberRelativeToContainer(otherMemberName);

    if (!IsMemberWritePrivateOrSkipped_(source.MemberSymbol.Symbol)) {
      this.diagnosticReporter_.ReportDiagnostic(
          source.MemberSymbol.Symbol,
          Rules.SourceMustBePrivate);
    }

    return source;
  }

  private static bool IsMemberWritePrivateOrSkipped_(ISymbol symbol)
    => symbol switch {
           IPropertySymbol propertySymbol
               => (propertySymbol.SetMethod
                                 ?.DeclaredAccessibility ??
                   Accessibility.Private) ==
                  Accessibility.Private,
           IFieldSymbol fieldSymbol
               => fieldSymbol.DeclaredAccessibility == Accessibility.Private,
       } ||
       symbol.HasAttribute<SkipAttribute>();
}

