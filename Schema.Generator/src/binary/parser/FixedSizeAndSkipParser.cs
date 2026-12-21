using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary;

internal static class FixedSizeAndSkipParser {
  public static FixedSizeModel? ParseFixedSize(
      IBetterSymbol targetBetterSymbol,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      string thisMemberName,
      bool isContainer,
      bool containerNeedsWrite,
      bool usesReadNewConstruction) {
    var attr = targetBetterSymbol.GetAttribute<FixedSizeAttribute>();
    if (attr == null) {
      return null;
    }

    var isInvalidAlignEnd =
        attr.AlignEnd != 0 && (attr.AlignEnd & (attr.AlignEnd - 1)) != 0;

    if (attr.HasConstSize) {
      return new FixedSizeModel(
          ConstSizeBytes: attr.SizeBytes,
          DynamicSizeChain: null,
          DynamicSizeRawName: null,
          FillByte: attr.FillByte,
          AlignEnd: attr.AlignEnd,
          IsInvalidAlignEnd: isInvalidAlignEnd);
    }

    var rawName = attr.SizeMemberName;
    if (string.IsNullOrWhiteSpace(rawName)) {
      return new FixedSizeModel(
          ConstSizeBytes: null,
          DynamicSizeChain: null,
          DynamicSizeRawName: rawName ?? string.Empty,
          FillByte: attr.FillByte,
          AlignEnd: attr.AlignEnd,
          IsInvalidDynamicTarget: true,
          IsInvalidAlignEnd: isInvalidAlignEnd);
    }

    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            targetBetterSymbol,
            containerBetterSymbol,
            rawName!,
            thisMemberName,
            assertOrder: !isContainer,
            assertAllUseSchema: false,
            out var chain,
            out var targetSym,
            out _,
            out var targetTypeInfo)) {
      return new FixedSizeModel(
          ConstSizeBytes: null,
          DynamicSizeChain: null,
          DynamicSizeRawName: rawName,
          FillByte: attr.FillByte,
          AlignEnd: attr.AlignEnd,
          IsInvalidAlignEnd: isInvalidAlignEnd);
    }

    var isInvalidTarget = targetTypeInfo is not IIntegerTypeInfo {
        IntegerType: not IntegerType.Undefined,
        IsNullable: false
    };
    var isUInt64 = targetTypeInfo is IIntegerTypeInfo {
        IntegerType: IntegerType.UInt64
    };
    var isWriteComputed =
        containerNeedsWrite && IsWriteComputedOrDeferred_(targetSym.Symbol);
    var isReadNewParent =
        usesReadNewConstruction && chain.ParentScopeHops > 0;

    return new FixedSizeModel(
        ConstSizeBytes: null,
        DynamicSizeChain: chain,
        DynamicSizeRawName: rawName,
        FillByte: attr.FillByte,
        AlignEnd: attr.AlignEnd,
        DynamicSizeIsUInt64: isUInt64,
        IsInvalidDynamicTarget: isInvalidTarget,
        IsWriteComputedTarget: isWriteComputed,
        IsReadNewParentError: isReadNewParent,
        IsInvalidAlignEnd: isInvalidAlignEnd);
  }

  public static SkipToPositionModel? ParseSkipToPosition(
      IBetterSymbol memberBetterSymbol,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      bool containerNeedsWrite,
      bool usesReadNewConstruction) {
    var attr = memberBetterSymbol.GetAttribute<SkipToPositionAttribute>();
    if (attr == null) {
      return null;
    }

    if (attr.HasConstPosition) {
      return new SkipToPositionModel(
          ConstBytePosition: attr.BytePosition,
          DynamicBytePositionChain: null,
          DynamicBytePositionRawName: null,
          FillByte: attr.FillByte);
    }

    var rawName = attr.BytePositionMemberName;
    if (string.IsNullOrWhiteSpace(rawName)) {
      return new SkipToPositionModel(
          ConstBytePosition: null,
          DynamicBytePositionChain: null,
          DynamicBytePositionRawName: rawName ?? string.Empty,
          FillByte: attr.FillByte,
          IsInvalidDynamicTarget: true);
    }

    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            rawName!,
            memberBetterSymbol.Name,
            assertOrder: true,
            assertAllUseSchema: false,
            out var chain,
            out var targetSym,
            out _,
            out var targetTypeInfo)) {
      return new SkipToPositionModel(
          ConstBytePosition: null,
          DynamicBytePositionChain: null,
          DynamicBytePositionRawName: rawName,
          FillByte: attr.FillByte);
    }

    var isInvalidTarget = targetTypeInfo is not IIntegerTypeInfo {
        IntegerType: not IntegerType.Undefined,
        IsNullable: false
    };
    var isUInt64 = targetTypeInfo is IIntegerTypeInfo {
        IntegerType: IntegerType.UInt64
    };
    var isWriteComputed =
        containerNeedsWrite && IsWriteComputedOrDeferred_(targetSym.Symbol);
    var isReadNewParent =
        usesReadNewConstruction && chain.ParentScopeHops > 0;

    return new SkipToPositionModel(
        ConstBytePosition: null,
        DynamicBytePositionChain: chain,
        DynamicBytePositionRawName: rawName,
        FillByte: attr.FillByte,
        DynamicBytePositionIsUInt64: isUInt64,
        IsInvalidDynamicTarget: isInvalidTarget,
        IsWriteComputedTarget: isWriteComputed,
        IsReadNewParentError: isReadNewParent);
  }

  private static bool IsWriteComputedOrDeferred_(ISymbol symbol)
    => symbol.HasAttribute<WSizeOfStreamAttribute>() ||
       symbol.HasAttribute<WSizeOfBasePositionScopeAttribute>() ||
       symbol.HasAttribute<WSizeOfMemberAttribute>() ||
       symbol.HasAttribute<WPointerToAttribute>() ||
       symbol.HasAttribute<WPointerToOrNullAttribute>() ||
       symbol.HasAttribute<WChecksumAttribute>() ||
       symbol.HasAttribute<WDeferToAttribute>() ||
       symbol.HasAttribute<WElementCountOfAttribute>() ||
       symbol.HasAttribute<WCharCountOfAttribute>() ||
       symbol.HasAttribute<WSequenceByteCountOfAttribute>() ||
       symbol.HasAttribute<WStringByteCountOfAttribute>() ||
       symbol.HasAttribute<WHasValueAttribute>() ||
       symbol.HasAttribute<WIsNullAttribute>() ||
       symbol.HasAttribute<WHasValueFlagAttribute>() ||
       symbol.HasAttribute<WIsNullFlagAttribute>() ||
       symbol.HasAttribute<RPositionAttribute>();
}
