using System;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class EndiannessParser {
  public EndiannessModel? ParseContainerEndianness(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol)
    => ParseEndiannessCore_(
        containerBetterSymbol,
        containerBetterSymbol,
        attachedMemberName: "",
        isContainer: true,
        reportDiagnostics: true);

  public EndiannessModel? ParseMemberEndianness(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol)
    => ParseEndiannessCore_(
        containerBetterSymbol,
        memberBetterSymbol,
        attachedMemberName: memberBetterSymbol.Name,
        isContainer: false,
        reportDiagnostics: true);

  public static bool TryResolveDynamicTarget(
      IDiagnosticReporter diagnosticReporter,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      string memberPath,
      string attachedMemberName,
      out IChain<IAccessChainNode>? chain,
      out IBetterSymbol? targetBetterSymbol,
      out ITypeSymbol? targetTypeSymbol,
      out ITypeInfo? targetTypeInfo,
      out DynamicEndiannessValueKind valueKind,
      out ushort bomValue,
      out bool isSelfSerializedMember) {
    valueKind = default;
    bomValue = 0xFEFF;
    isSelfSerializedMember = false;

    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            diagnosticReporter,
            containerBetterSymbol,
            memberPath,
            attachedMemberName,
            assertOrder: false,
            assertAllUseSchema: false,
            out chain,
            out targetBetterSymbol,
            out targetTypeSymbol,
            out targetTypeInfo)) {
      return false;
    }

    if (targetBetterSymbol == null || targetTypeSymbol == null) {
      return false;
    }

    var unwrappedType = targetTypeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    if (unwrappedType.IsType<Endianness>()) {
      valueKind = DynamicEndiannessValueKind.ENDIANNESS_ENUM;
    } else if (unwrappedType.SpecialType == SpecialType.System_Boolean) {
      valueKind = DynamicEndiannessValueKind.BOOL_IS_BIG_ENDIAN;
    } else if (unwrappedType.SpecialType == SpecialType.System_UInt16) {
      valueKind = DynamicEndiannessValueKind.BOM_UINT16;
      var bomAttr = targetBetterSymbol.Symbol
                                      .GetAttributeData<BomEndiannessAttribute>()
                                      .FirstOrDefault();
      if (bomAttr != null &&
          bomAttr.ConstructorArguments.Length >= 1 &&
          bomAttr.ConstructorArguments[0].Value is ushort customBom) {
        bomValue = customBom;
      }
    } else {
      return false;
    }

    if (chain.ParentScopeHops == 0 &&
        !chain.Path.Contains('.')) {
      isSelfSerializedMember =
          !targetBetterSymbol.HasAttribute<IgnoreAttribute>() &&
          !targetBetterSymbol.Symbol.HasAttribute<InjectFromContextAttribute>();
    }

    return true;
  }

  private static EndiannessModel? ParseEndiannessCore_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol targetSymbol,
      string attachedMemberName,
      bool isContainer,
      bool reportDiagnostics) {
    if (isContainer &&
        targetSymbol.GetAttribute<BomEndiannessAttribute>() is { } bomAttr) {
      return new EndiannessModel(
          EndiannessBindingKind.BOM,
          BigEndianBom: bomAttr.BigEndianBom);
    }

    var attr = targetSymbol.GetAttribute<EndiannessAttribute>();
    if (attr == null) {
      return null;
    }

    if (!attr.IsDynamic) {
      return new EndiannessModel(
          EndiannessBindingKind.STATIC,
          StaticEndianness: attr.Endianness);
    }

    IDiagnosticReporter reporter = reportDiagnostics ? targetSymbol : NullDiagnosticReporter.INSTANCE;
    if (!TryResolveDynamicTarget(
            reporter,
            containerBetterSymbol,
            attr.MemberName!,
            attachedMemberName,
            out _,
            out var memberSym,
            out _,
            out _,
            out var valueKind,
            out var bomValue,
            out var isSelfSerialized)) {
      return null;
    }

    return new EndiannessModel(
        EndiannessBindingKind.DYNAMIC_MEMBER,
        DynamicMemberPath: attr.MemberName!,
        DynamicValueKind: valueKind,
        DynamicMemberIsSelfSerialized: isSelfSerialized,
        DynamicSelfMemberName: memberSym!.Name,
        BigEndianBom: bomValue);
  }
}
