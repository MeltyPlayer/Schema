using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal static class UnionParser {
  public static bool TryParseUnionMember(
      IBetterSymbol memberBetterSymbol,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      ITypeInfo memberTypeInfo,
      bool isReadOnly,
      bool isNullable,
      out UnionMemberType? unionMemberType) {
    var switchOnAttr = memberBetterSymbol.GetAttribute<SwitchOnAttribute>();
    if (switchOnAttr == null) {
      unionMemberType = null;
      return false;
    }

    var containerTypeSymbol = containerBetterSymbol.TypedSymbol;
    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            switchOnAttr.TagMemberName,
            memberBetterSymbol.Name,
            assertOrder: true,
            assertAllUseSchema: false,
            out var accessChainToTag,
            out var tagMemberSymbol,
            out var tagTypeSymbol,
            out var tagTypeInfo)) {
      unionMemberType = null;
      return false;
    }

    if (tagTypeSymbol == null || tagTypeInfo == null) {
      unionMemberType = null;
      return false;
    }

    var declaredTargetNonNullableType = memberTypeInfo.TypeSymbol.AsNonNullable();
    var declaredIsObject =
        declaredTargetNonNullableType.SpecialType == SpecialType.System_Object;

    var unwrappedTagType = tagTypeSymbol.AsNonNullable();
    var tagKind = ResolveTagKindFromSymbol_(tagTypeSymbol);
    var tagIntType = tagKind == SwitchTagKind.ENUM &&
                     unwrappedTagType.IsEnum(out var enumUnderlying)
        ? enumUnderlying
        : tagTypeInfo is IIntegerTypeInfo intInfo
            ? intInfo.IntegerType
            : IntegerType.Undefined;
    var hasInvalidTagType =
        tagKind == SwitchTagKind.INTEGER &&
        ((tagIntType == IntegerType.Undefined &&
          unwrappedTagType.SpecialType is not (SpecialType.System_Boolean or SpecialType.System_Char)) ||
         (tagTypeInfo is IPrimitiveTypeInfo {
             PrimitiveType: SchemaPrimitiveType.Int128 or SchemaPrimitiveType.UInt128
         }));
    var isTagIgnored =
        tagMemberSymbol.Symbol.HasAttribute<IgnoreAttribute>() ||
        tagMemberSymbol.Symbol.HasAttribute<InjectFromContextAttribute>();

    var (cases, finalDefaultCase, validCaseConstants, validRangeIntervals, hasOverlappingTagRanges) =
        ParseSwitchCasesAndDefault_(
            memberBetterSymbol,
            declaredTargetNonNullableType,
            declaredIsObject,
            tagTypeSymbol,
            tagTypeInfo,
            tagIntType: tagIntType,
            tagKind: tagKind,
            isTagNullable: tagTypeInfo?.IsNullable ?? false,
            containerTypeSymbol);

    var (tagDisplayName, missingCases) = UnionIntervalAnalyzer.ComputeMissingClosedDomainCases(
        tagTypeSymbol,
        tagKind,
        tagTypeInfo?.IsNullable ?? false,
        validCaseConstants,
        extraTagConstants: [],
        validRangeIntervals,
        hasDefaultCase: finalDefaultCase != null,
        hasAnyValidCase: validCaseConstants.Count > 0 || validRangeIntervals.Count > 0);

    unionMemberType = new UnionMemberType(
        IsReadOnly: isReadOnly,
        IsNullable: isNullable,
        AccessChainToTag: accessChainToTag,
        TagKind: tagKind,
        TagIntegerType: tagIntType,
        IsTagReadOnly: tagTypeInfo.IsReadOnly,
        IsTagNullable: tagTypeInfo.IsNullable,
        Cases: cases,
        DefaultCase: finalDefaultCase,
        TagDisplayName: tagDisplayName,
        MissingCases: missingCases,
        IsTagIgnored: isTagIgnored,
        HasOverlappingTagRanges: hasOverlappingTagRanges,
        HasInvalidTagType: hasInvalidTagType);
    return true;
  }

  public static bool TryParseSwitchOnElements(
      IBetterSymbol memberBetterSymbol,
      INamedTypeSymbol containerTypeSymbol,
      ITypeInfo elementTypeInfo,
      bool isElementNullable,
      out SwitchOnElementsModel? switchOnElementsModel) {
    var inlineAttrData =
        memberBetterSymbol.Symbol
                          .GetAttributeData<SwitchOnElementsAttribute>()
                          .FirstOrDefault();
    var inlineAttr = memberBetterSymbol.GetAttribute<SwitchOnElementsAttribute>();
    if (inlineAttr == null || inlineAttrData == null) {
      switchOnElementsModel = null;
      return false;
    }

    WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
        inlineAttrData,
        out var rawTagTypeSymbol);
    var tagTypeSymbol = rawTagTypeSymbol?.AsNonNullable();
    var tagIntType = inlineAttr.TagIntegerType;
    var hasInvalidTagType =
        (tagTypeSymbol == null || tagTypeSymbol.SpecialType != SpecialType.System_String) &&
        tagIntType == IntegerType.Undefined &&
        tagTypeSymbol?.IsEnum(out _) != true;

    SwitchTagKind tagKind;
    if (tagTypeSymbol?.SpecialType == SpecialType.System_String) {
      tagKind = SwitchTagKind.STRING;
    } else if (tagTypeSymbol?.IsEnum(out var enumUnderlying) == true) {
      tagKind = SwitchTagKind.ENUM;
      tagIntType = enumUnderlying;
    } else {
      tagKind = SwitchTagKind.INTEGER;
    }

    var tagQualifiedName = tagTypeSymbol != null
        ? containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(tagTypeSymbol)
        : tagIntType.GetTypeName();

    var declaredElemNonNull = elementTypeInfo.TypeSymbol.AsNonNullable();
    var declaredIsObject =
        declaredElemNonNull.SpecialType == SpecialType.System_Object;

    var (cases, defaultCase, validCaseConstants, validRangeIntervals, hasOverlappingTagRanges) =
        ParseSwitchCasesAndDefault_(
            memberBetterSymbol,
            declaredElemNonNull,
            declaredIsObject,
            tagTypeSymbol,
            null,
            tagIntType,
            tagKind,
            isTagNullable: false,
            containerTypeSymbol);

    var extraEndTags = new List<TypedConstant>();
    string? endTagLiteral = null;
    var hasInvalidEndTag = false;
    var endTagArg = inlineAttrData.NamedArguments
                                  .FirstOrDefault(na => na.Key == nameof(SwitchOnElementsAttribute.EndTag))
                                  .Value;
    if (!endTagArg.IsNull && endTagArg.Value != null) {
      var endStatus = UnionTagHelper.ValidateTagConstant(
          endTagArg,
          tagTypeSymbol,
          tagKind,
          tagIntType);
      if (endStatus != UnionTagValidationStatus.VALID) {
        hasInvalidEndTag = true;
      } else {
        extraEndTags.Add(endTagArg);
        endTagLiteral = UnionTagHelper.FormatTagLiteral(
            endTagArg,
            tagTypeSymbol,
            tagKind,
            tagIntType,
            containerTypeSymbol);
      }
    }

    var sentinelAttrData =
        memberBetterSymbol.Symbol
                          .GetAttributeData<UntilSentinelAttribute>()
                          .FirstOrDefault();
    if (sentinelAttrData is { ConstructorArguments.Length: 1 }) {
      var sentinelConst = sentinelAttrData.ConstructorArguments[0];
      if (!sentinelConst.IsNull &&
          sentinelConst.Value != null &&
          UnionTagHelper.ValidateTagConstant(sentinelConst, tagTypeSymbol, tagKind, tagIntType) ==
          UnionTagValidationStatus.VALID) {
        extraEndTags.Add(sentinelConst);
      }
    }

    var (tagDisplayName, missingCases) = UnionIntervalAnalyzer.ComputeMissingClosedDomainCases(
        tagTypeSymbol,
        tagKind,
        isTagNullable: false,
        validCaseConstants,
        extraEndTags,
        validRangeIntervals,
        hasDefaultCase: defaultCase != null,
        hasAnyValidCase: validCaseConstants.Count > 0 || validRangeIntervals.Count > 0);

    var isSerializable = containerTypeSymbol.Implements<IBinarySerializable>();
    var hasPeekTagWithSizeType =
        inlineAttr.PeekTag && inlineAttr.SizeType != IntegerType.Undefined;
    var hasPeekTagWithNullCase =
        inlineAttr.PeekTag &&
        (cases.Any(c => c.IsNullCase) || defaultCase is { IsNullCase: true });
    var hasRangeWithoutWritableTagOnWrite =
        isSerializable &&
        !inlineAttr.PeekTag &&
        cases.Any(c => c.IsRange &&
                       !c.IsNullCase &&
                       (c.InlineMemberType != null ||
                        !c.HasSwitchTag ||
                        string.IsNullOrEmpty(c.SwitchTagMemberName)));

    var peekEndTag = inlineAttr.PeekEndTag;
    var reverseBytes = inlineAttr.ReverseBytes;
    var hasPeekEndTagWithoutEndTag = peekEndTag && endTagArg.IsNull;
    var hasPeekEndTagWithEndTagIncludesSize = peekEndTag && inlineAttr.EndTagIncludesSize;
    var hasInvalidReverseBytes =
        reverseBytes && (tagKind != SwitchTagKind.STRING || inlineAttr.TagCharCount == 0);

    switchOnElementsModel = new SwitchOnElementsModel(
        TagKind: tagKind,
        TagIntegerType: tagIntType,
        TagQualifiedName: tagQualifiedName,
        TagCharCount: inlineAttr.TagCharCount,
        SizeType: inlineAttr.SizeType,
        IncludedHeaderBytes: inlineAttr.IncludedHeaderBytes,
        EndTagLiteral: endTagLiteral,
        EndTagIncludesSize: inlineAttr.EndTagIncludesSize,
        Cases: cases,
        DefaultCase: defaultCase,
        HasInvalidEndTag: hasInvalidEndTag,
        HasInvalidTagType: hasInvalidTagType,
        TagDisplayName: tagDisplayName,
        MissingCases: missingCases,
        PeekTag: inlineAttr.PeekTag,
        HasOverlappingTagRanges: hasOverlappingTagRanges,
        HasPeekTagWithSizeType: hasPeekTagWithSizeType,
        HasPeekTagWithNullCase: hasPeekTagWithNullCase,
        HasRangeWithoutWritableTagOnWrite: hasRangeWithoutWritableTagOnWrite,
        PeekEndTag: peekEndTag,
        ReverseBytes: reverseBytes,
        HasPeekEndTagWithoutEndTag: hasPeekEndTagWithoutEndTag,
        HasPeekEndTagWithEndTagIncludesSize: hasPeekEndTagWithEndTagIncludesSize,
        HasInvalidReverseBytes: hasInvalidReverseBytes);
    return true;
  }

  public static SwitchTagKind ResolveTagKindFromSymbol_(ITypeSymbol tagTypeSymbol) {
    var unwrapped = tagTypeSymbol.AsNonNullable();
    if (unwrapped.SpecialType == SpecialType.System_String) {
      return SwitchTagKind.STRING;
    }
    if (unwrapped.TypeKind == TypeKind.Enum) {
      return SwitchTagKind.ENUM;
    }
    return SwitchTagKind.INTEGER;
  }

  public static (
      EquatableArray<UnionCaseModel> Cases,
      UnionCaseModel? DefaultCase,
      IReadOnlyList<TypedConstant> ValidCaseConstants,
      IReadOnlyList<NumericTagInterval> ValidRangeIntervals,
      bool HasOverlappingTagRanges)
      ParseSwitchCasesAndDefault_(
          IBetterSymbol memberBetterSymbol,
          ITypeSymbol declaredTargetNonNullableType,
          bool declaredIsObject,
          ITypeSymbol? tagTypeSymbol,
          ITypeInfo? tagTypeInfo,
          IntegerType tagIntType,
          SwitchTagKind tagKind,
          bool isTagNullable,
          INamedTypeSymbol containerTypeSymbol) {
    var effectiveTagIntType = tagIntType;
    if (effectiveTagIntType == IntegerType.Undefined &&
        tagTypeSymbol?.AsNonNullable().IsEnum(out var enumUnderlying) == true) {
      effectiveTagIntType = enumUnderlying;
    }
    if (effectiveTagIntType == IntegerType.Undefined &&
        tagTypeInfo is IIntegerTypeInfo intInfo) {
      effectiveTagIntType = intInfo.IntegerType;
    }

    var parsedCases = new List<(ITypeSymbol? Type, UnionCaseModel Model)>();
    var validCaseConstants = new List<TypedConstant>();
    var pointIntervals = new List<NumericTagInterval>();
    var rangeIntervals = new List<NumericTagInterval>();
    UnionCaseModel? parsedDefaultCase = null;
    ITypeSymbol? parsedDefaultTargetType = null;

    UnionCaseModel BuildTargetCaseModel(
        string tagLiteral,
        TypedConstant targetConst,
        UnionTagValidationStatus tagValidationStatus,
        out ITypeSymbol? resolvedTargetType,
        EquatableArray<string> additionalTagLiterals = default,
        EquatableArray<UnionTagValidationStatus> additionalTagStatuses = default,
        bool isRange = false,
        string? rangeEndLiteral = null,
        string? rangeStartUnderlyingLiteral = null,
        string? rangeEndUnderlyingLiteral = null,
        bool isRangeReversed = false,
        bool hasUnsupportedRangeTagType = false,
        bool hasEmptyTagList = false) {
      if (targetConst.IsNull || targetConst.Value == null) {
        resolvedTargetType = null;
        return new UnionCaseModel(
            TagLiteral: tagLiteral,
            IsNullCase: true,
            NonNullableTargetQualifiedName: "",
            IsTargetChild: false,
            IsTargetStruct: false,
            IsTargetValid: true,
            TagValidationStatus: tagValidationStatus,
            AdditionalTagLiterals: additionalTagLiterals,
            AdditionalTagValidationStatuses: additionalTagStatuses,
            IsRange: isRange,
            RangeEndLiteral: rangeEndLiteral,
            RangeStartUnderlyingLiteral: rangeStartUnderlyingLiteral,
            RangeEndUnderlyingLiteral: rangeEndUnderlyingLiteral,
            IsRangeReversed: isRangeReversed,
            HasUnsupportedRangeTagType: hasUnsupportedRangeTagType,
            HasEmptyTagList: hasEmptyTagList);
      }

      if (targetConst.Value is not ITypeSymbol targetSym) {
        resolvedTargetType = null;
        return new UnionCaseModel(
            TagLiteral: tagLiteral,
            IsNullCase: false,
            NonNullableTargetQualifiedName: "",
            IsTargetChild: false,
            IsTargetStruct: false,
            IsTargetValid: false,
            TagValidationStatus: tagValidationStatus,
            AdditionalTagLiterals: additionalTagLiterals,
            AdditionalTagValidationStatuses: additionalTagStatuses,
            IsRange: isRange,
            RangeEndLiteral: rangeEndLiteral,
            RangeStartUnderlyingLiteral: rangeStartUnderlyingLiteral,
            RangeEndUnderlyingLiteral: rangeEndUnderlyingLiteral,
            IsRangeReversed: isRangeReversed,
            HasUnsupportedRangeTagType: hasUnsupportedRangeTagType,
            HasEmptyTagList: hasEmptyTagList);
      }

      var parsedTarget = ParseTargetType_(
          targetSym,
          declaredTargetNonNullableType,
          declaredIsObject,
          memberBetterSymbol,
          containerTypeSymbol);
      resolvedTargetType = parsedTarget.NonNullableSymbol;
      var usesReadNewOnly = UsesStaticReadNewOnly_(parsedTarget.NonNullableSymbol);

      string? switchTagMemberName = null;
      string? switchTagQualifiedTypeName = null;
      var hasSwitchTag = false;
      var isSwitchTagWritableMember = false;
      var hasSwitchTagTypeMismatch = false;
      var needsSwitchTagCast = false;

      if (parsedTarget.InlineMemberType == null &&
          parsedTarget.NonNullableSymbol is INamedTypeSymbol namedTarget &&
          SwitchTagParser.TryFindSwitchTag(
              namedTarget,
              containerTypeSymbol,
              null,
              out var switchTagNullable) &&
          switchTagNullable is { } switchTag) {
        hasSwitchTag = true;
        switchTagMemberName = switchTag.HasPropertyOrField ? switchTag.Name : null;
        switchTagQualifiedTypeName = switchTag.QualifiedTypeName;
        isSwitchTagWritableMember = switchTag.IsWritableMember && !switchTag.IsInitOnly;
        var compatible = SwitchTagParser.AreTypesCompatible(
            tagTypeSymbol,
            tagKind,
            effectiveTagIntType,
            isTagNullable,
            switchTag.TypeSymbol,
            out needsSwitchTagCast);
        hasSwitchTagTypeMismatch = !compatible;
      }

      var namedTargetSymbol = parsedTarget.NonNullableSymbol as INamedTypeSymbol;
      var targetDiCtor = namedTargetSymbol != null
          ? DiConstructorParser.TryParseContainerDiConstructor(
              namedTargetSymbol,
              containerTypeSymbol)
          : null;
      var hasAccessibleParameterlessCtor =
          namedTargetSymbol == null ||
          DiConstructorParser.HasAccessibleParameterlessConstructor(
              namedTargetSymbol,
              containerTypeSymbol);

      return new UnionCaseModel(
          TagLiteral: tagLiteral,
          IsNullCase: false,
          NonNullableTargetQualifiedName: parsedTarget.QualifiedName,
          IsTargetChild: parsedTarget.IsChild,
          IsTargetStruct: parsedTarget.IsStruct,
          IsTargetValid: parsedTarget.IsValid,
          TagValidationStatus: tagValidationStatus,
          InlineMemberType: parsedTarget.InlineMemberType,
          ImplementsInstanceRead: !usesReadNewOnly,
          HasStaticReadNew: DiConstructorParser.HasStaticReadNew(
              parsedTarget.NonNullableSymbol,
              usesReadNewOnly),
          AdditionalTagLiterals: additionalTagLiterals,
          AdditionalTagValidationStatuses: additionalTagStatuses,
          IsRange: isRange,
          RangeEndLiteral: rangeEndLiteral,
          RangeStartUnderlyingLiteral: rangeStartUnderlyingLiteral,
          RangeEndUnderlyingLiteral: rangeEndUnderlyingLiteral,
          IsRangeReversed: isRangeReversed,
          HasUnsupportedRangeTagType: hasUnsupportedRangeTagType,
          HasEmptyTagList: hasEmptyTagList,
          SwitchTagMemberName: switchTagMemberName,
          SwitchTagQualifiedTypeName: switchTagQualifiedTypeName,
          HasSwitchTag: hasSwitchTag,
          IsSwitchTagWritableMember: isSwitchTagWritableMember,
          HasSwitchTagTypeMismatch: hasSwitchTagTypeMismatch,
          NeedsSwitchTagCast: needsSwitchTagCast,
          DiConstructor: targetDiCtor,
          HasAccessibleParameterlessCtor: hasAccessibleParameterlessCtor);
    }

    foreach (var attributeData in memberBetterSymbol.Symbol.GetAttributes()) {
      if (attributeData.AttributeClass == null) {
        continue;
      }

      if (attributeData.AttributeClass.IsType<SwitchDefaultAttribute>()) {
        if (attributeData.ConstructorArguments.Length != 1) {
          continue;
        }

        var defaultTargetConst = attributeData.ConstructorArguments[0];
        if (!defaultTargetConst.IsNull &&
            defaultTargetConst.Value is not ITypeSymbol) {
          continue;
        }

        parsedDefaultCase = BuildTargetCaseModel(
            "",
            defaultTargetConst,
            UnionTagValidationStatus.VALID,
            out parsedDefaultTargetType);
        continue;
      }

      if (attributeData.AttributeClass.IsType<SwitchCaseRangeAttribute>()) {
        if (attributeData.ConstructorArguments.Length != 3) {
          continue;
        }

        var startConst = attributeData.ConstructorArguments[0];
        var endConst = attributeData.ConstructorArguments[1];
        var targetConst = attributeData.ConstructorArguments[2];
        if (!targetConst.IsNull && targetConst.Value is not ITypeSymbol) {
          continue;
        }

        var hasUnsupportedRangeType =
            tagKind == SwitchTagKind.STRING ||
            tagTypeSymbol?.AsNonNullable().SpecialType
                is SpecialType.System_Boolean
                or SpecialType.System_Single
                or SpecialType.System_Double;

        var startStatus = ValidateTagConstant(
            startConst,
            tagTypeSymbol,
            tagKind,
            effectiveTagIntType,
            isTagNullable: false);
        var endStatus = ValidateTagConstant(
            endConst,
            tagTypeSymbol,
            tagKind,
            effectiveTagIntType,
            isTagNullable: false);
        var combinedStatus = startStatus != UnionTagValidationStatus.VALID
            ? startStatus
            : endStatus;

        var isRangeReversed = false;
        if (!hasUnsupportedRangeType &&
            combinedStatus == UnionTagValidationStatus.VALID &&
            UnionIntervalAnalyzer.TryBuildPointInterval(
                startConst.Value,
                tagTypeSymbol,
                tagKind,
                effectiveTagIntType,
                out var startInterval) &&
            UnionIntervalAnalyzer.TryBuildPointInterval(
                endConst.Value,
                tagTypeSymbol,
                tagKind,
                effectiveTagIntType,
                out var endInterval)) {
          var cmp = startInterval.IsUnsigned
              ? startInterval.UStart.CompareTo(endInterval.UStart)
              : startInterval.SStart.CompareTo(endInterval.SStart);
          if (cmp > 0) {
            isRangeReversed = true;
          } else {
            rangeIntervals.Add(new NumericTagInterval(
                IsRange: true,
                IsUnsigned: startInterval.IsUnsigned,
                UStart: startInterval.UStart,
                UEnd: endInterval.UStart,
                SStart: startInterval.SStart,
                SEnd: endInterval.SStart));
          }
        }

        var startLit = FormatTagLiteral(
            startConst,
            tagTypeSymbol,
            tagKind,
            effectiveTagIntType,
            containerTypeSymbol);
        var endLit = FormatTagLiteral(
            endConst,
            tagTypeSymbol,
            tagKind,
            effectiveTagIntType,
            containerTypeSymbol);
        string? startUnderlyingLit = null;
        string? endUnderlyingLit = null;
        if (tagKind == SwitchTagKind.ENUM &&
            effectiveTagIntType != IntegerType.Undefined &&
            !startConst.IsNull && startConst.Value != null &&
            !endConst.IsNull && endConst.Value != null) {
          var underlyingPrim = effectiveTagIntType.AsPrimitiveType().GetUnderlyingPrimitiveType();
          startUnderlyingLit = UnionTagHelper.FormatNumericTagLiteral(startConst.Value, underlyingPrim);
          endUnderlyingLit = UnionTagHelper.FormatNumericTagLiteral(endConst.Value, underlyingPrim);
        }

        var rangeModel = BuildTargetCaseModel(
            startLit,
            targetConst,
            combinedStatus,
            out var rangeTargetType,
            isRange: true,
            rangeEndLiteral: endLit,
            rangeStartUnderlyingLiteral: startUnderlyingLit,
            rangeEndUnderlyingLiteral: endUnderlyingLit,
            isRangeReversed: isRangeReversed,
            hasUnsupportedRangeTagType: hasUnsupportedRangeType);
        parsedCases.Add((rangeTargetType, rangeModel));
        continue;
      }

      if (!attributeData.AttributeClass.IsType<SwitchCaseAttribute>() ||
          attributeData.ConstructorArguments.Length != 2) {
        continue;
      }

      var ctorParams = attributeData.AttributeConstructor?.Parameters;
      var isMultiTagCtor =
          ctorParams is { Length: 2 } && ctorParams.Value[1].IsParams;

      TypedConstant targetConstant;
      IReadOnlyList<TypedConstant> tagConstants;
      if (isMultiTagCtor) {
        targetConstant = attributeData.ConstructorArguments[0];
        var arrConst = attributeData.ConstructorArguments[1];
        tagConstants = arrConst.Kind == TypedConstantKind.Array
            ? arrConst.Values
            : System.Array.Empty<TypedConstant>();
      } else {
        tagConstants = [attributeData.ConstructorArguments[0]];
        targetConstant = attributeData.ConstructorArguments[1];
      }

      if (!targetConstant.IsNull && targetConstant.Value is not ITypeSymbol) {
        continue;
      }

      if (tagConstants.Count == 0) {
        var emptyModel = BuildTargetCaseModel(
            "",
            targetConstant,
            UnionTagValidationStatus.VALID,
            out var emptyTargetType,
            hasEmptyTagList: true);
        parsedCases.Add((emptyTargetType, emptyModel));
        continue;
      }

      var tagLiterals = new List<string>(tagConstants.Count);
      var tagStatuses = new List<UnionTagValidationStatus>(tagConstants.Count);
      foreach (var tc in tagConstants) {
        var status = ValidateTagConstant(
            tc,
            tagTypeSymbol,
            tagKind,
            effectiveTagIntType,
            tagTypeInfo?.IsNullable ?? false);
        tagStatuses.Add(status);
        if (status == UnionTagValidationStatus.VALID) {
          validCaseConstants.Add(tc);
          if (UnionIntervalAnalyzer.TryBuildPointInterval(
                  tc.Value,
                  tagTypeSymbol,
                  tagKind,
                  effectiveTagIntType,
                  out var ptInterval)) {
            pointIntervals.Add(ptInterval);
          }
        }
        tagLiterals.Add(UnionTagHelper.FormatTagLiteral(
            tc,
            tagTypeSymbol,
            tagKind,
            effectiveTagIntType,
            containerTypeSymbol));
      }

      var caseModel = BuildTargetCaseModel(
          tagLiterals[0],
          targetConstant,
          tagStatuses[0],
          out var caseTargetType,
          additionalTagLiterals: tagLiterals.Skip(1).ToEquatableArray(),
          additionalTagStatuses: tagStatuses.Skip(1).ToEquatableArray());
      parsedCases.Add((caseTargetType, caseModel));
    }

    var hasOverlappingTagRanges =
        UnionIntervalAnalyzer.DetectOverlappingRanges(pointIntervals, rangeIntervals);

    var allWriteOrderInput = parsedDefaultCase != null
        ? parsedCases.Append((parsedDefaultTargetType, parsedDefaultCase)).ToList()
        : parsedCases;
    var orderedAll = UnionTagHelper.ComputeWriteOrders(allWriteOrderInput);
    var cases = orderedAll.Take(parsedCases.Count).ToEquatableArray();
    var finalDefaultCase = parsedDefaultCase != null
        ? orderedAll[parsedCases.Count]
        : null;
    return (cases, finalDefaultCase, validCaseConstants, rangeIntervals, hasOverlappingTagRanges);
  }

  public static (
      ITypeSymbol NonNullableSymbol,
      string QualifiedName,
      bool IsChild,
      bool IsStruct,
      bool IsValid,
      IMemberType? InlineMemberType) ParseTargetType_(
      ITypeSymbol targetTypeSymbol,
      ITypeSymbol declaredTargetNonNullableType,
      bool declaredIsObject,
      IBetterSymbol memberBetterSymbol,
      INamedTypeSymbol containerTypeSymbol) {
    var nonNullableSymbol = targetTypeSymbol.AsNonNullable();
    var qualifiedName =
        containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(nonNullableSymbol);
    var isAssignable = declaredIsObject ||
                       UnionTagHelper.IsAssignableTo(
                           nonNullableSymbol,
                           declaredTargetNonNullableType);

    if (nonNullableSymbol.IsKnownStruct(out var knownStruct)) {
      var numFmt = NumberType.Undefined;
      if (SchemaTypeSpec.TryGetKnownStructComponentCount(knownStruct, out _) &&
          memberBetterSymbol.GetAttribute<NumberFormatAttribute>() is {
              NumberType: var nt and not NumberType.Undefined
          } &&
          SchemaTypeSpec.Get(nt).ByteSize != null) {
        numFmt = nt;
      }

      var knownType = new KnownStructMemberType(
          IsReadOnly: false,
          IsNullable: false,
          KnownStruct: knownStruct,
          NonNullableQualifiedName: qualifiedName,
          IsColumnMajor: memberBetterSymbol.HasAttribute<ColumnMajorAttribute>(),
          NumberFormat: numFmt);
      return (nonNullableSymbol, qualifiedName, false, true, isAssignable, knownType);
    }

    if (TypeInfoParser.Instance.ParseTypeSymbol(
            nonNullableSymbol,
            false,
            out var targetTypeInfo) == TypeInfoParser.ParseStatus.SUCCESS) {
      if (targetTypeInfo is IPrimitiveTypeInfo primitiveTypeInfo &&
          primitiveTypeInfo.PrimitiveType is not (SchemaPrimitiveType.Int128
                                              or SchemaPrimitiveType.UInt128
                                              or SchemaPrimitiveType.Undefined)) {
        var wrapped = MemberReferenceUtil.WrapTypeInfoWithMemberType(
            targetTypeInfo,
            containerTypeSymbol,
            null!);
        if (wrapped is IntegerMemberType intMember) {
          if (nonNullableSymbol.IsEnum(out var enumUnderlying)) {
            wrapped = intMember with {
                UseAltFormat = true,
                AltFormat = enumUnderlying.AsNumberType(),
            };
          } else if (intMember.PrimitiveType == SchemaPrimitiveType.Boolean) {
            var intFormat = memberBetterSymbol.GetAttribute<IntegerFormatAttribute>();
            var boolFormat = intFormat is { IntegerType: not IntegerType.Undefined }
                ? intFormat.IntegerType.AsNumberType()
                : NumberType.Byte;
            wrapped = intMember with {
                UseAltFormat = true,
                AltFormat = boolFormat,
            };
          }
        }
        return (nonNullableSymbol, qualifiedName, false, nonNullableSymbol.IsStruct(), isAssignable, wrapped);
      }

      if (targetTypeInfo is IStringTypeInfo) {
        var encodingAttr = memberBetterSymbol.GetAttribute<StringEncodingAttribute>();
        var wrapped = new StringType(
            IsReadOnly: false,
            IsNullable: false,
            EncodingType: encodingAttr?.EncodingType ?? TextEncoding.Ascii,
            IsNullTerminated: true,
            LengthSourceType: StringCountType.NullTerminated,
            ImmediateLengthType: default,
            LengthMember: null,
            ConstLength: 0,
            Terminator: default);
        return (nonNullableSymbol, qualifiedName, false, false, isAssignable, wrapped);
      }
    }

    var isValid =
        nonNullableSymbol.TypeKind is TypeKind.Class or TypeKind.Struct &&
        nonNullableSymbol is not INamedTypeSymbol { IsUnboundGenericType: true } &&
        !nonNullableSymbol.IsAbstract &&
        !nonNullableSymbol.IsKnownStruct(out _) &&
        nonNullableSymbol.IsAtLeastAsBinaryConvertibleAs(containerTypeSymbol) &&
        isAssignable;

    var isChild = false;
    if (nonNullableSymbol.IsChild(out var expectedParentTypeSymbol)) {
      if (containerTypeSymbol.Implements(expectedParentTypeSymbol)) {
        isChild = true;
      } else {
        memberBetterSymbol.ReportDiagnostic(
            Rules.ChildTypeCanOnlyBeContainedInParent);
      }
    }

    return (nonNullableSymbol, qualifiedName, isChild, nonNullableSymbol.IsStruct(), isValid, null);
  }

  private static bool UsesStaticReadNewOnly_(ITypeSymbol symbol)
    => (symbol.ImplementsGenericBinaryDeserializable() &&
        !symbol.Implements<IBinaryDeserializable>()) ||
       (symbol is INamedTypeSymbol named &&
        named.HasAttribute<BinarySchemaAttribute>() &&
        ReadNewParser.AnalyzePreMemberParse(named).UsesReadNewConstruction);

  public static UnionTagValidationStatus ValidateTagConstant(
      TypedConstant tagConstant,
      ITypeSymbol? tagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      bool isTagNullable = false)
    => UnionTagHelper.ValidateTagConstant(
        tagConstant,
        tagTypeSymbol,
        tagKind,
        tagIntType,
        isTagNullable);

  public static string FormatTagLiteral(
      TypedConstant tagConstant,
      ITypeSymbol? tagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      INamedTypeSymbol containerTypeSymbol)
    => UnionTagHelper.FormatTagLiteral(
        tagConstant,
        tagTypeSymbol,
        tagKind,
        tagIntType,
        containerTypeSymbol);
}

