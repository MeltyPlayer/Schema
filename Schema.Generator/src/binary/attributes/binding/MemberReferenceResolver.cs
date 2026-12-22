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

  public bool TryGetAccessChainRelativeToContainer(
      string otherMemberPath,
      bool assertOrder,
      bool assertAllUseSchema,
      out IChain<IAccessChainNode> chain,
      out ITypeInfo targetTypeInfo)
    => AccessChainUtil.TryGetAccessChainForRelativeMember(
        this.diagnosticReporter_,
        this.containerTypeSymbol_,
        otherMemberPath,
        this.attachedMemberName_,
        assertOrder,
        assertAllUseSchema,
        out chain,
        out _,
        out _,
        out targetTypeInfo);

  public bool TryGetReadTimeOnlySourceRelativeToContainer(
      string otherMemberName,
      out IMemberReference reference)
    => this.TryGetReadTimeOnlySourceRelativeToContainer(
        otherMemberName,
        out reference,
        out _,
        out _);

  public bool TryGetReadTimeOnlySourceRelativeToContainer(
      string otherMemberName,
      out IMemberReference reference,
      out IBetterSymbol memberSymbol,
      out ITypeInfo memberTypeInfo) {
    if (!SymbolTypeUtil.TryGetMemberRelativeToAnother(
            this.diagnosticReporter_,
            this.containerTypeSymbol_,
            otherMemberName,
            this.attachedMemberName_,
            true,
            out memberSymbol,
            out _,
            out memberTypeInfo)) {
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

  private MemberReference CreateReference_(
      string name,
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo) {
    ExtractMetadata_(memberSymbol,
                     memberTypeInfo,
                     this.containerTypeSymbol_.TypedSymbol,
                     this.containerTypeSymbol_.SymbolCache,
                     out var isInteger,
                     out var isFloat,
                     out var isBool,
                     out var isSequence,
                     out var isString,
                     out var primitiveType,
                     out var stringEncoding,
                     out var sequenceLengthName,
                     out var fixedElementByteSize,
                     out var hasPointersToElements,
                     out var referencedSequenceType,
                     out var sequenceElementIsInteger,
                     out var sequenceElementIsNullable,
                     out var sequenceElementPrimitiveType,
                     out var sequenceElementIsSequence,
                     out var sequenceElementIsString,
                     out var innerSequenceLengthName,
                     out var innerFixedElementByteSize);
    return new MemberReference(name,
                               memberTypeInfo.IsNullable,
                               isInteger,
                               isFloat,
                               isBool,
                               isSequence,
                               isString,
                               primitiveType,
                               stringEncoding,
                               sequenceLengthName,
                               fixedElementByteSize,
                               hasPointersToElements,
                               referencedSequenceType,
                               sequenceElementIsInteger,
                               sequenceElementIsNullable,
                               sequenceElementPrimitiveType,
                               sequenceElementIsSequence,
                               sequenceElementIsString,
                               innerSequenceLengthName,
                               innerFixedElementByteSize);
  }

  private static void ExtractMetadata_(
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo,
      INamedTypeSymbol containerTypeSymbol,
      BetterSymbolCache symbolCache,
      out bool isInteger,
      out bool isFloat,
      out bool isBool,
      out bool isSequence,
      out bool isString,
      out SchemaPrimitiveType primitiveType,
      out TextEncoding stringEncoding,
      out string sequenceLengthName,
      out int? fixedElementByteSize,
      out bool hasPointersToElements,
      out SequenceType referencedSequenceType,
      out bool sequenceElementIsInteger,
      out bool sequenceElementIsNullable,
      out SchemaPrimitiveType sequenceElementPrimitiveType,
      out bool sequenceElementIsSequence,
      out bool sequenceElementIsString,
      out string innerSequenceLengthName,
      out int? innerFixedElementByteSize) {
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
    hasPointersToElements =
        memberSymbol.HasAttribute<PointersToElementsAttribute>() ||
        memberSymbol.HasAttribute<PointersToElementsOrNullAttribute>() ||
        memberSymbol.HasAttribute<RPointersToElementsAttribute>() ||
        memberSymbol.HasAttribute<RPointersToElementsOrNullAttribute>();
    fixedElementByteSize = null;
    referencedSequenceType = default;
    sequenceElementIsInteger = false;
    sequenceElementIsNullable = false;
    sequenceElementPrimitiveType = SchemaPrimitiveType.Undefined;
    sequenceElementIsSequence = false;
    sequenceElementIsString = false;
    innerSequenceLengthName = "";
    innerFixedElementByteSize = null;
    if (memberTypeInfo is ISequenceTypeInfo seqTypeInfo) {
      referencedSequenceType = seqTypeInfo.SequenceType;
      var elemInfo = seqTypeInfo.ElementTypeInfo;
      sequenceElementIsInteger = elemInfo is IIntegerTypeInfo;
      sequenceElementIsNullable = elemInfo.IsNullable;
      sequenceElementPrimitiveType =
          (elemInfo as IPrimitiveTypeInfo)?.PrimitiveType ??
          SchemaPrimitiveType.Undefined;
      sequenceElementIsSequence = elemInfo is ISequenceTypeInfo;
      sequenceElementIsString = elemInfo is IStringTypeInfo;
      if (elemInfo is ISequenceTypeInfo innerSeqInfo) {
        innerSequenceLengthName = innerSeqInfo.LengthName;
        innerFixedElementByteSize = TryGetFixedElementByteSize_(
            memberSymbol,
            innerSeqInfo.ElementTypeInfo,
            containerTypeSymbol,
            symbolCache);
      }

      if (!hasPointersToElements) {
        fixedElementByteSize = TryGetFixedElementByteSize_(
            memberSymbol,
            elemInfo,
            containerTypeSymbol,
            symbolCache);
      }
    }
  }

  private static int? TryGetFixedElementByteSize_(
      IBetterSymbol memberSymbol,
      ITypeInfo elementTypeInfo,
      INamedTypeSymbol containerTypeSymbol,
      BetterSymbolCache symbolCache) {
    if (elementTypeInfo is INumberTypeInfo &&
        memberSymbol.GetAttribute<FixedPointAttribute>() is { } fpAttr) {
      return SizeUtil.TryGetSize(fpAttr.IntegerType, out var fpSize)
          ? fpSize
          : null;
    }

    if (elementTypeInfo is IPrimitiveTypeInfo elemPrimInfo) {
      if (memberSymbol.GetAttribute<NumberFormatAttribute>() is { } numFmt &&
          numFmt.NumberType != NumberType.Undefined) {
        return SchemaTypeSpec.TryGet(numFmt.NumberType.AsPrimitiveType(), out var numSpec)
            ? numSpec.ByteSize
            : null;
      }
      if (memberSymbol.GetAttribute<IntegerFormatAttribute>() is { } intFmt &&
          intFmt.IntegerType != IntegerType.Undefined) {
        return SizeUtil.TryGetSize(intFmt.IntegerType, out var intSize)
            ? intSize
            : null;
      }
      if (elemPrimInfo.TypeSymbol.IsEnum(out var enumUnderlying)) {
        return SizeUtil.TryGetSize(enumUnderlying, out var enumSize)
            ? enumSize
            : null;
      }
      return SizeUtil.TryGetSize(elemPrimInfo.PrimitiveType, out var primSize)
          ? primSize
          : null;
    }

    if (elementTypeInfo is IStringTypeInfo) {
      if (memberSymbol.GetAttribute<StringByteCountAttribute>() is {
              Method: StringCountType.Const,
              ConstByteCount: var constByteCount
          }) {
        return checked((int) constByteCount);
      }

      if (memberSymbol.GetAttribute<CharCountAttribute>() is {
              Method: StringCountType.Const,
              ConstLength: var constCharCount
          } &&
          SizeUtil.TryGetEncodingCharLength(
              GetStringEncoding_(memberSymbol.Symbol),
              out var charByteSize)) {
        return checked((int) constCharCount * charByteSize);
      }
    }

    if (MemberReferenceUtil.IsKnownStruct(
            elementTypeInfo.TypeSymbol,
            out var knownStruct)) {
      if (SchemaTypeSpec.TryGetKnownStructComponentCount(knownStruct, out var compCount) &&
          memberSymbol.GetAttribute<NumberFormatAttribute>() is { } ksNumFmt &&
          ksNumFmt.NumberType != NumberType.Undefined) {
        return SchemaTypeSpec.TryGet(ksNumFmt.NumberType.AsPrimitiveType(), out var numSpec) &&
               numSpec.ByteSize is { } compSize
            ? compCount * compSize
            : null;
      }

      return SizeUtil.GetSize(knownStruct);
    }

    if (elementTypeInfo is IContainerTypeInfo &&
        elementTypeInfo.TypeSymbol is INamedTypeSymbol elemNamed &&
        SizeUtil.TryGetSizeOfContainer(elemNamed, symbolCache, out var containerSize)) {
      return containerSize;
    }

    return null;
  }

  private static TextEncoding GetStringEncoding_(ISymbol symbol) {
    foreach (var attr in symbol.GetAttributeData<StringEncodingAttribute>()) {
      if (attr.ConstructorArguments.Length > 0 &&
          attr.ConstructorArguments[0].Value is int rawValue) {
        return (TextEncoding) rawValue;
      }
    }

    return TextEncoding.Ascii;
  }

  private static bool IsMemberWritePrivateOrSkipped_(ISymbol symbol)
    => symbol switch {
           IPropertySymbol propertySymbol
               => propertySymbol.SetMethod is { IsInitOnly: true } ||
                  (propertySymbol.SetMethod
                                 ?.DeclaredAccessibility ??
                   Accessibility.Private) ==
                  Accessibility.Private,
           IFieldSymbol fieldSymbol
               => fieldSymbol.DeclaredAccessibility == Accessibility.Private,
           _ => false,
       } ||
       symbol.HasAttribute<IgnoreAttribute>() ||
       symbol.HasAttribute<InjectFromContextAttribute>();
}
