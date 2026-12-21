using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal static class PointerAttributeParseHelper {
  public static void ParseOriginModifiers(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      long pointerOrigin,
      string? pointerOriginMemberName,
      bool assertOrder,
      bool usesReadNewConstruction,
      out IChain<IAccessChainNode>? originMemberChain,
      out bool hasConflictingOrigin,
      out bool hasInvalidOriginMember,
      out bool isReadNewParentOriginError) {
    originMemberChain = null;
    hasConflictingOrigin = pointerOrigin != 0 && pointerOriginMemberName != null;
    hasInvalidOriginMember = false;
    isReadNewParentOriginError = false;

    if (pointerOriginMemberName == null) {
      return;
    }

    if (string.IsNullOrWhiteSpace(pointerOriginMemberName)) {
      hasInvalidOriginMember = true;
      return;
    }

    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            pointerOriginMemberName,
            memberBetterSymbol.Name,
            assertOrder: assertOrder,
            assertAllUseSchema: false,
            out var chain,
            out _,
            out _,
            out var originTypeInfo)) {
      return;
    }

    if (originTypeInfo is not IIntegerTypeInfo {
            IntegerType: not IntegerType.Undefined,
            IsNullable: false
        }) {
      hasInvalidOriginMember = true;
      return;
    }

    originMemberChain = chain;
    if (usesReadNewConstruction && chain.ParentScopeHops > 0) {
      isReadNewParentOriginError = true;
    }
  }

  public static void ParseBaseModifiers(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      AttributeData? attrData,
      string? baseName,
      bool assertOrder,
      bool assertAllUseSchema,
      out IChain<IAccessChainNode>? baseChain,
      out SchemaKeyModel baseDeferred,
      out SchemaKeyModel baseLabel) {
    baseChain = null;
    baseDeferred = SchemaKeyModel.None;
    baseLabel = SchemaKeyModel.None;

    if (!string.IsNullOrWhiteSpace(baseName)) {
      AccessChainUtil.TryGetAccessChainForRelativeMember(
          memberBetterSymbol,
          containerBetterSymbol,
          baseName!,
          memberBetterSymbol.Name,
          assertOrder: assertOrder,
          assertAllUseSchema: assertAllUseSchema,
          out baseChain);
    }

    if (attrData != null) {
      SchemaKeyParser.TryParseBaseDeferredNamedArg(
          attrData,
          out var hasBaseDeferred,
          out var parsedDeferred,
          out var isInvalidDeferred);
      if (hasBaseDeferred && !isInvalidDeferred) {
        baseDeferred = parsedDeferred;
      }

      SchemaKeyParser.TryParseBaseLabelNamedArg(
          attrData,
          out var hasBaseLabel,
          out var parsedLabel,
          out var isInvalidLabel);
      if (hasBaseLabel && !isInvalidLabel) {
        baseLabel = parsedLabel;
      }
    }
  }

  public static void ParseBoolConditionModifier(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      string? conditionMemberName,
      out IChain<IAccessChainNode>? conditionChain,
      out bool isInvalid) {
    conditionChain = null;
    isInvalid = false;
    if (conditionMemberName == null) {
      return;
    }

    if (string.IsNullOrWhiteSpace(conditionMemberName)) {
      isInvalid = true;
      return;
    }

    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            conditionMemberName,
            memberBetterSymbol.Name,
            assertOrder: false,
            assertAllUseSchema: false,
            out var chain,
            out _,
            out _,
            out var typeInfo)) {
      return;
    }

    if (typeInfo is not { Kind: SchemaTypeKind.BOOL, IsNullable: false }) {
      isInvalid = true;
      return;
    }

    conditionChain = chain;
  }
}

