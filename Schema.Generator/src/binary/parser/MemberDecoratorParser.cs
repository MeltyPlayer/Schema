using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.parser;

internal readonly record struct MemberDecorators(
    BoundAlignStart? AlignStart,
    AlignEndModel? AlignEnd,
    uint? PadStart,
    byte PadStartFillByte,
    uint? PadEnd,
    byte PadEndFillByte,
    IIfAttribute? If,
    IOffset? Offset,
    IScopedSizeAttribute? ScopedSize,
    SchemaKeyModel DeferredKey,
    EquatableArray<SchemaKeyModel> MarkLabels,
    bool IsPosition,
    bool IsShared,
    EndiannessModel? Endianness,
    bool IsNotEof = false,
    uint? MinRemainingBytes = null,
    bool IsChunkMember = false,
    SkipToPositionModel? SkipToPosition = null,
    FixedSizeModel? FixedSize = null);

internal static class MemberDecoratorParser {
  public static MemberDecorators Parse(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      ITypeInfo memberTypeInfo,
      BoundMemberAttributes boundAttributes,
      bool containerNeedsWrite = false,
      bool usesReadNewConstruction = false) {
    var alignStart = boundAttributes.GetAlignStart();
    var alignEnd = boundAttributes.GetAlignEnd();
    var padStartAttr = memberBetterSymbol.GetAttribute<PadStartAttribute>();
    var padStart = padStartAttr?.Count;
    var padStartFillByte = padStartAttr?.FillByte ?? 0;
    var padEndAttr = memberBetterSymbol.GetAttribute<PadEndAttribute>();
    var padEnd = padEndAttr?.Count;
    var padEndFillByte = padEndAttr?.FillByte ?? 0;
    var skipToPosition = FixedSizeAndSkipParser.ParseSkipToPosition(
        memberBetterSymbol,
        containerBetterSymbol,
        containerNeedsWrite,
        usesReadNewConstruction);
    var fixedSize = FixedSizeAndSkipParser.ParseFixedSize(
        memberBetterSymbol,
        containerBetterSymbol,
        memberBetterSymbol.Name,
        isContainer: false,
        containerNeedsWrite,
        usesReadNewConstruction);

    var isPosition = false;
    if (memberBetterSymbol.GetAttribute<RPositionAttribute>() != null) {
      isPosition = true;
      if (memberTypeInfo is not IIntegerTypeInfo {
              IntegerType: IntegerType.Int64
          }) {
        memberBetterSymbol.ReportDiagnostic(Rules.NotSupported);
      }
    }

    var ifAttribute = boundAttributes.GetIf();
    var offset = ParseOffset_(
        containerBetterSymbol,
        memberBetterSymbol,
        containerNeedsWrite,
        usesReadNewConstruction);
    var scopedSizeAttribute = boundAttributes.GetScopedSize();
    var deferredKey =
        SchemaKeyParser.GetMemberDeferKey(memberBetterSymbol.Symbol);
    var markLabels = ParseMarkLabels_(memberBetterSymbol.Symbol);
    var isShared = memberBetterSymbol.HasAttribute<SharedReferenceAttribute>();
    var endianness =
        new EndiannessParser().ParseMemberEndianness(
            containerBetterSymbol,
            memberBetterSymbol);
    var isNotEof = memberBetterSymbol.HasAttribute<RIfNotEofAttribute>();
    var minRemainingBytes =
        memberBetterSymbol.GetAttribute<RIfRemainingBytesAtLeastAttribute>()
            ?.MinBytes;
    var isChunkMember =
        memberBetterSymbol.HasAttribute<ChunkCaseAttribute>() ||
        memberBetterSymbol.HasAttribute<ChunkDefaultAttribute>();

    return new MemberDecorators(
        AlignStart: alignStart,
        AlignEnd: alignEnd,
        PadStart: padStart,
        PadStartFillByte: padStartFillByte,
        PadEnd: padEnd,
        PadEndFillByte: padEndFillByte,
        If: ifAttribute,
        Offset: offset,
        ScopedSize: scopedSizeAttribute,
        DeferredKey: deferredKey,
        MarkLabels: markLabels,
        IsPosition: isPosition,
        IsShared: isShared,
        Endianness: endianness,
        IsNotEof: isNotEof,
        MinRemainingBytes: minRemainingBytes,
        IsChunkMember: isChunkMember,
        SkipToPosition: skipToPosition,
        FixedSize: fixedSize);
  }

  private static EquatableArray<SchemaKeyModel> ParseMarkLabels_(
      ISymbol memberSymbol) {
    var list = new List<SchemaKeyModel>();
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var attrData in memberSymbol.GetAttributeData<WMarkLabelAttribute>()) {
      if (SchemaKeyParser.TryParseMarkLabelAttribute(attrData, out var key) &&
          seen.Add(key.CanonicalKey)) {
        list.Add(key);
      }
    }
    return list.Count == 0
        ? EquatableArray<SchemaKeyModel>.Empty
        : list.ToEquatableArray();
  }

  private static IOffset? ParseOffset_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      bool containerNeedsWrite,
      bool usesReadNewConstruction) {
    var atPositionAttribute =
        (IAtPointerAttribute?) memberBetterSymbol
            .GetAttribute<RAtPointerAttribute>() ??
        memberBetterSymbol.GetAttribute<RAtPointerOrNullAttribute>();
    if (atPositionAttribute == null) {
      return null;
    }

    IChain<IAccessChainNode>? baseChain = null;
    if (!string.IsNullOrWhiteSpace(atPositionAttribute.Base)) {
      AccessChainUtil.TryGetAccessChainForRelativeMember(
          memberBetterSymbol,
          containerBetterSymbol,
          atPositionAttribute.Base!,
          memberBetterSymbol.Name,
          assertOrder: true,
          assertAllUseSchema: false,
          out baseChain);
    }

    var nullIfZeroResolved =
        (atPositionAttribute as RAtPointerOrNullAttribute)?.NullIfZeroResolved ?? false;
    PointerAttributeParseHelper.ParseOriginModifiers(
        containerBetterSymbol,
        memberBetterSymbol,
        atPositionAttribute.PointerOrigin,
        atPositionAttribute.PointerOriginMember,
        assertOrder: true,
        usesReadNewConstruction,
        out var originMemberChain,
        out var hasConflictingOrigin,
        out var hasInvalidOriginMember,
        out var isReadNewParentOriginError);

    if (atPositionAttribute.OffsetName is { } offsetName) {
      SymbolTypeUtil.TryGetMemberRelativeToAnother(
          memberBetterSymbol,
          containerBetterSymbol,
          offsetName,
          memberBetterSymbol.Name,
          true,
          out _,
          out _,
          out var offsetTypeInfo);

      var offsetSeqInfo = offsetTypeInfo as ISequenceTypeInfo;
      var offsetIsSequence =
          offsetSeqInfo is {
              ArrayRank: 1,
              ElementTypeInfo: IIntegerTypeInfo { IsNullable: false }
          };
      var offsetIntType = offsetIsSequence
          ? ((IIntegerTypeInfo) offsetSeqInfo!.ElementTypeInfo).IntegerType
          : (offsetTypeInfo as IIntegerTypeInfo)?.IntegerType;

      PointerResolverParser.TryParse(
          containerBetterSymbol,
          memberBetterSymbol,
          atPositionAttribute.Resolver,
          offsetIntType,
          out var resolverChain,
          out var resolverAddressTypeName);

      ParseIndexAndStride_(
          containerBetterSymbol,
          memberBetterSymbol,
          atPositionAttribute,
          offsetIsSequence,
          containerNeedsWrite,
          usesReadNewConstruction,
          out var indexChain,
          out var indexRawName,
          out var indexIsUInt64,
          out var isInvalidIndexTarget,
          out var hasStrideWithoutIndex,
          out var hasIndexOnSeq,
          out var isReadNewParentIndex,
          out var hasIndexedConvertible);

      return new OffsetModel(
          offsetName,
          null,
          atPositionAttribute.NullValue,
          baseChain,
          atPositionAttribute.SelfRelative,
          offsetIntType,
          atPositionAttribute.BytesPerUnit,
          atPositionAttribute.FromEnd,
          atPositionAttribute.OffsetBias,
          atPositionAttribute.PointerOrigin,
          atPositionAttribute.AddressMask,
          OffsetMemberIsSequence: offsetIsSequence,
          OffsetSequenceType: offsetSeqInfo?.SequenceType ?? default,
          ResolverChain: resolverChain,
          ResolverAddressTypeQualifiedName: resolverAddressTypeName,
          IndexChain: indexChain,
          IndexRawName: indexRawName,
          IndexIsUInt64: indexIsUInt64,
          StrideBytes: atPositionAttribute.Stride,
          IsInvalidIndexTarget: isInvalidIndexTarget,
          HasStrideWithoutIndex: hasStrideWithoutIndex,
          HasIndexOnSequenceOffset: hasIndexOnSeq,
          IsReadNewParentIndexError: isReadNewParentIndex,
          HasIndexedRAtPointerOnConvertible: hasIndexedConvertible,
          PointerOriginMemberChain: originMemberChain,
          NullIfZeroResolved: nullIfZeroResolved,
          HasConflictingOrigin: hasConflictingOrigin,
          HasInvalidOriginMember: hasInvalidOriginMember,
          IsReadNewParentOriginError: isReadNewParentOriginError);
    }

    if (atPositionAttribute.ConstOffset is { } constOffset) {
      PointerResolverParser.TryParse(
          containerBetterSymbol,
          memberBetterSymbol,
          atPositionAttribute.Resolver,
          null,
          out var resolverChain,
          out var resolverAddressTypeName);

      ParseIndexAndStride_(
          containerBetterSymbol,
          memberBetterSymbol,
          atPositionAttribute,
          offsetIsSequence: false,
          containerNeedsWrite,
          usesReadNewConstruction,
          out var indexChain,
          out var indexRawName,
          out var indexIsUInt64,
          out var isInvalidIndexTarget,
          out var hasStrideWithoutIndex,
          out var hasIndexOnSeq,
          out var isReadNewParentIndex,
          out var hasIndexedConvertible);

      return new OffsetModel(
          null,
          constOffset,
          atPositionAttribute.NullValue,
          baseChain,
          atPositionAttribute.SelfRelative,
          BytesPerUnit: atPositionAttribute.BytesPerUnit,
          FromEnd: atPositionAttribute.FromEnd,
          OffsetBias: atPositionAttribute.OffsetBias,
          PointerOrigin: atPositionAttribute.PointerOrigin,
          AddressMask: atPositionAttribute.AddressMask,
          ResolverChain: resolverChain,
          ResolverAddressTypeQualifiedName: resolverAddressTypeName,
          IndexChain: indexChain,
          IndexRawName: indexRawName,
          IndexIsUInt64: indexIsUInt64,
          StrideBytes: atPositionAttribute.Stride,
          IsInvalidIndexTarget: isInvalidIndexTarget,
          HasStrideWithoutIndex: hasStrideWithoutIndex,
          HasIndexOnSequenceOffset: hasIndexOnSeq,
          IsReadNewParentIndexError: isReadNewParentIndex,
          HasIndexedRAtPointerOnConvertible: hasIndexedConvertible,
          PointerOriginMemberChain: originMemberChain,
          NullIfZeroResolved: nullIfZeroResolved,
          HasConflictingOrigin: hasConflictingOrigin,
          HasInvalidOriginMember: hasInvalidOriginMember,
          IsReadNewParentOriginError: isReadNewParentOriginError);
    }

    return null;
  }

  private static void ParseIndexAndStride_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      IAtPointerAttribute atPositionAttribute,
      bool offsetIsSequence,
      bool containerNeedsWrite,
      bool usesReadNewConstruction,
      out IChain<IAccessChainNode>? indexChain,
      out string? indexRawName,
      out bool indexIsUInt64,
      out bool isInvalidIndexTarget,
      out bool hasStrideWithoutIndex,
      out bool hasIndexOnSequenceOffset,
      out bool isReadNewParentIndexError,
      out bool hasIndexedOnConvertible) {
    indexChain = null;
    indexRawName = null;
    indexIsUInt64 = false;
    isInvalidIndexTarget = false;
    hasStrideWithoutIndex = false;
    hasIndexOnSequenceOffset = false;
    isReadNewParentIndexError = false;
    hasIndexedOnConvertible = false;

    var rawIndex = atPositionAttribute.Index;
    if (rawIndex == null) {
      if (atPositionAttribute.Stride != 0) {
        hasStrideWithoutIndex = true;
        hasIndexedOnConvertible = containerNeedsWrite;
      }
      return;
    }

    hasIndexedOnConvertible = containerNeedsWrite;

    if (string.IsNullOrWhiteSpace(rawIndex)) {
      isInvalidIndexTarget = true;
      indexRawName = rawIndex;
      return;
    }

    indexRawName = rawIndex;
    if (offsetIsSequence) {
      hasIndexOnSequenceOffset = true;
      return;
    }

    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            rawIndex,
            memberBetterSymbol.Name,
            assertOrder: true,
            assertAllUseSchema: false,
            out var chain,
            out _,
            out _,
            out var indexTypeInfo)) {
      return;
    }

    if (indexTypeInfo is not IIntegerTypeInfo {
            IntegerType: not IntegerType.Undefined,
            IsNullable: false
        } intInfo) {
      isInvalidIndexTarget = true;
      return;
    }

    indexChain = chain;
    indexIsUInt64 = intInfo.IntegerType == IntegerType.UInt64;
    if (usesReadNewConstruction && chain.ParentScopeHops > 0) {
      isReadNewParentIndexError = true;
    }
  }
}
