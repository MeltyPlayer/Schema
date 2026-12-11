using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.binary.attributes;

/// <summary>
///   Resolves member names that were passed into schema attributes relative
///   to the container of the member that the attribute is attached to.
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

  public bool TryGetWriteTargetRelativeToContainer(
      string otherMemberPath,
      out IMemberReference reference) {
    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            this.diagnosticReporter_,
            this.containerTypeSymbol_,
            otherMemberPath,
            this.attachedMemberName_,
            assertOrder: false,
            assertAllUseSchema: false,
            out _,
            out var memberSymbol,
            out _,
            out var memberTypeInfo)) {
      reference = null!;
      return false;
    }

    reference = CreateReference_(otherMemberPath, memberSymbol, memberTypeInfo);
    return true;
  }

  public bool TryGetOtherMemberRelativeToContainer(
      string otherMemberName,
      out IMemberReference reference,
      bool assertOrder = true) {
    if (!SymbolTypeUtil.TryGetMemberRelativeToAnother(
            this.diagnosticReporter_,
            this.containerTypeSymbol_,
            otherMemberName,
            this.attachedMemberName_,
            assertOrder,
            out var memberSymbol,
            out _,
            out var memberTypeInfo)) {
      reference = null!;
      return false;
    }

    reference = CreateReference_(otherMemberName, memberSymbol, memberTypeInfo);
    return true;
  }

  public bool TryGetAccessChainRelativeToContainer(
      string otherMemberPath,
      bool assertOrder,
      bool assertAllUseSchema,
      out IChain<IAccessChainNode> chain)
    => AccessChainUtil.TryGetAccessChainForRelativeMember(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberPath,
        this.attachedMemberName_,
        assertOrder,
        assertAllUseSchema,
        out chain);

  public bool TryGetReadTimeOnlySourceRelativeToContainer(
      string otherMemberName,
      out IMemberReference reference) {
    if (!SymbolTypeUtil.TryGetMemberRelativeToAnother(
            this.diagnosticReporter_,
            this.containerTypeSymbol_,
            otherMemberName,
            this.attachedMemberName_,
            true,
            out var memberSymbol,
            out _,
            out var memberTypeInfo)) {
      reference = null!;
      return false;
    }

    if (!IsMemberWritePrivateOrSkipped_(memberSymbol.Symbol)) {
      this.diagnosticReporter_.ReportDiagnostic(
          memberSymbol.Symbol,
          Rules.SourceMustBePrivate);
    }

    reference = CreateReference_(otherMemberName, memberSymbol, memberTypeInfo);
    return true;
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
    primitiveType = (memberTypeInfo as IPrimitiveTypeInfo)?.PrimitiveType ??
                    SchemaPrimitiveType.Undefined;
    isFloat = SchemaTypeSpec.TryGet(primitiveType, out var spec) && spec.IsFloat;
    isBool = memberTypeInfo is IBoolTypeInfo;
    isSequence = memberTypeInfo is ISequenceTypeInfo;
    isString = memberTypeInfo is IStringTypeInfo;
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

    return StringEncodingType.Ascii;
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
       symbol.HasAttribute<InjectIntoContextAttribute>();
}
