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
  private readonly IDiagnosticReporter diagnosticReporter_;
  private readonly IBetterSymbol<INamedTypeSymbol> containerTypeSymbol_;
  private readonly string attachedMemberName_;

  public MemberReferenceResolver(
      IDiagnosticReporter diagnosticReporter,
      IBetterSymbol<INamedTypeSymbol> containerTypeSymbol,
      string attachedMemberName) {
    this.diagnosticReporter_ = diagnosticReporter;
    this.containerTypeSymbol_ = containerTypeSymbol;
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
        out _,
        out var memberTypeInfo);

    return CreateReference_(memberName, memberSymbol, memberTypeInfo);
  }

  public IMemberReference GetWriteTargetRelativeToContainer(
      string otherMemberPath) {
    if (otherMemberPath.IndexOf('.') < 0) {
      return this.GetMemberRelativeToContainer(otherMemberPath);
    }

    AccessChainUtil.GetAccessChainForRelativeMember(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberPath,
        this.attachedMemberName_,
        assertOrder: false,
        assertAllUseSchema: false,
        out var memberSymbol,
        out _,
        out var memberTypeInfo);

    return CreateReference_(otherMemberPath, memberSymbol, memberTypeInfo);
  }

  public IMemberReference<T> GetWriteTargetRelativeToContainer<T>(
      string otherMemberPath) {
    if (otherMemberPath.IndexOf('.') < 0) {
      return this.GetMemberRelativeToContainer<T>(otherMemberPath);
    }

    AccessChainUtil.GetAccessChainForRelativeMember(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberPath,
        this.attachedMemberName_,
        assertOrder: false,
        assertAllUseSchema: false,
        out var memberSymbol,
        out _,
        out var memberTypeInfo);

    if (!memberTypeInfo.TypeSymbol.Implements<T>()) {
      Asserts.Fail(
          $"Type of member, {memberTypeInfo.TypeSymbol}, does not match expected type: {typeof(T)}");
    }

    return CreateTypedReference_<T>(otherMemberPath, memberSymbol, memberTypeInfo);
  }

  public IMemberReference<T> GetMemberRelativeToContainer<T>(
      string memberName) {
    SymbolTypeUtil.GetMemberInContainer(
        this.containerTypeSymbol_,
        memberName,
        out var memberSymbol,
        out _,
        out var memberTypeInfo);

    if (!memberTypeInfo.TypeSymbol.Implements<T>()) {
      Asserts.Fail(
          $"Type of member, {memberTypeInfo.TypeSymbol}, does not match expected type: {typeof(T)}");
    }

    return CreateTypedReference_<T>(memberName, memberSymbol, memberTypeInfo);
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
        out _,
        out var memberTypeInfo);

    return CreateReference_(otherMemberName, memberSymbol, memberTypeInfo);
  }

  public IChain<IAccessChainNode> GetAccessChainRelativeToContainer(
      string otherMemberPath,
      bool assertOrder,
      bool assertAllUseSchema = false)
    => AccessChainUtil.GetAccessChainForRelativeMember(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberPath,
        this.attachedMemberName_,
        assertOrder,
        assertAllUseSchema);

  public IMemberReference GetReadTimeOnlySourceRelativeToContainer(
      string otherMemberName) {
    SymbolTypeUtil.GetMemberRelativeToAnother(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberName,
        this.attachedMemberName_,
        true,
        out var memberSymbol,
        out _,
        out var memberTypeInfo);

    if (!IsMemberWritePrivateOrSkipped_(memberSymbol.Symbol)) {
      this.diagnosticReporter_.ReportDiagnostic(
          memberSymbol.Symbol,
          Rules.SourceMustBePrivate);
    }

    return CreateReference_(otherMemberName, memberSymbol, memberTypeInfo);
  }

  private static MemberReference CreateReference_(
      string name,
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo) {
    ExtractMetadata_(memberSymbol,
                     memberTypeInfo,
                     out var isInteger,
                     out var isFloat,
                     out var isBool,
                     out var isSequence,
                     out var isString,
                     out var primitiveType,
                     out var stringEncoding,
                     out var sequenceLengthName);
    return new MemberReference(name,
                               memberTypeInfo.IsNullable,
                               isInteger,
                               isFloat,
                               isBool,
                               isSequence,
                               isString,
                               primitiveType,
                               stringEncoding,
                               sequenceLengthName);
  }

  private static MemberReference<T> CreateTypedReference_<T>(
      string name,
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo) {
    ExtractMetadata_(memberSymbol,
                     memberTypeInfo,
                     out var isInteger,
                     out var isFloat,
                     out var isBool,
                     out var isSequence,
                     out var isString,
                     out var primitiveType,
                     out var stringEncoding,
                     out var sequenceLengthName);
    return new MemberReference<T>(name,
                                  memberTypeInfo.IsNullable,
                                  isInteger,
                                  isFloat,
                                  isBool,
                                  isSequence,
                                  isString,
                                  primitiveType,
                                  stringEncoding,
                                  sequenceLengthName);
  }

  private static void ExtractMetadata_(
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo,
      out bool isInteger,
      out bool isFloat,
      out bool isBool,
      out bool isSequence,
      out bool isString,
      out SchemaPrimitiveType primitiveType,
      out StringEncodingType stringEncoding,
      out string sequenceLengthName) {
    isInteger = memberTypeInfo is IIntegerTypeInfo;
    isFloat = memberTypeInfo is INumberTypeInfo {
        NumberType: (SchemaNumberType.HALF
                     or SchemaNumberType.SINGLE
                     or SchemaNumberType.DOUBLE
                     or SchemaNumberType.SN8
                     or SchemaNumberType.SN16
                     or SchemaNumberType.UN8
                     or SchemaNumberType.UN16)
    };
    isBool = memberTypeInfo is IBoolTypeInfo;
    isSequence = memberTypeInfo is ISequenceTypeInfo;
    isString = memberTypeInfo is IStringTypeInfo;
    primitiveType = (memberTypeInfo as IPrimitiveTypeInfo)?.PrimitiveType ??
                    SchemaPrimitiveType.UNDEFINED;
    stringEncoding = GetStringEncoding_(memberSymbol.Symbol);
    sequenceLengthName =
        (memberTypeInfo as ISequenceTypeInfo)?.LengthName ?? "";
  }

  private static StringEncodingType GetStringEncoding_(ISymbol symbol) {
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() ==
          typeof(StringEncodingAttribute).FullName &&
          attr.ConstructorArguments.Length > 0 &&
          attr.ConstructorArguments[0].Value is int rawValue) {
        return (StringEncodingType) rawValue;
      }
    }

    return StringEncodingType.ASCII;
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
       symbol.HasAttribute<IgnoreAttribute>() ||
       symbol.HasAttribute<InjectAttribute>();
}
