using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.parser;
using schema.binary.text;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal static class ChunksParser {
  public static bool HasIChunksInterface(INamedTypeSymbol containerSymbol)
    => containerSymbol.AllInterfaces.Any(
        i => IsGenericIChunks_(i) || IsNonGenericIChunks_(i));

  public static ChunksModel? Parse(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IReadOnlyList<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)> membersWithSymbols,
      bool hasNonContiguousChunkMembers) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    var chunksAttrData =
        containerSymbol.GetAttributeData<ChunksAttribute>().FirstOrDefault();
    var chunksAttr = containerBetterSymbol.GetAttribute<ChunksAttribute>();
    if (chunksAttr == null || chunksAttrData == null) {
      return null;
    }

    WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
        chunksAttrData,
        out var rawTagTypeSymbol);
    var tagTypeSymbol = rawTagTypeSymbol?.AsNonNullable();

    var tagIntType = chunksAttr.TagIntegerType;
    SwitchTagKind tagKind;
    if (tagTypeSymbol?.SpecialType == SpecialType.System_String ||
        (tagTypeSymbol == null && tagIntType == IntegerType.Undefined && chunksAttr.TagCharCount > 0)) {
      tagKind = SwitchTagKind.STRING;
    } else if (tagTypeSymbol?.IsEnum(out var enumUnderlying) == true) {
      tagKind = SwitchTagKind.ENUM;
      tagIntType = enumUnderlying;
    } else {
      tagKind = SwitchTagKind.INTEGER;
    }

    var hasInvalidTagType =
        tagKind == SwitchTagKind.INTEGER && tagIntType == IntegerType.Undefined;

    var tagQualifiedName = tagTypeSymbol != null
        ? FormatChunkTypeQualifiedName_(containerSymbol, tagTypeSymbol)
        : tagKind == SwitchTagKind.STRING
            ? "string"
            : SchemaGeneratorUtil.GetTypeName(tagIntType.AsNumberType());

    // Inspect explicit IChunks / IChunks<TTag, TValueBase> interfaces on the container.
    var genericIChunksInterfaces = containerSymbol
                                   .AllInterfaces
                                   .Where(IsGenericIChunks_)
                                   .ToList();
    var hasNonGenericIChunksInterface = containerSymbol
                                       .AllInterfaces
                                       .Any(IsNonGenericIChunks_);
    var hasDuplicateIChunksInterfaces = genericIChunksInterfaces.Count > 1;
    var explicitGenericIChunks =
        genericIChunksInterfaces.Count == 1 ? genericIChunksInterfaces[0] : null;
    var hasExplicitGenericIChunks = containerSymbol.Interfaces.Any(IsGenericIChunks_);

    // Inspect explicit ValueType from [Chunks<TTag, TValueBase>] or [Chunks(..., ValueType = typeof(...))].
    ITypeSymbol? attrValueTypeSymbol = null;
    if (chunksAttrData.AttributeClass is { IsGenericType: true, TypeArguments.Length: 2 }) {
      attrValueTypeSymbol = chunksAttrData.AttributeClass.TypeArguments[1];
    } else {
      var vtArg = chunksAttrData.NamedArguments
                                .FirstOrDefault(na => na.Key == nameof(ChunksAttribute.ValueType))
                                .Value;
      if (!vtArg.IsNull && vtArg.Value is ITypeSymbol vtSym) {
        attrValueTypeSymbol = vtSym;
      }
    }

    var preserveOrder = chunksAttr.PreserveOrder;
    var hasPartialReadOnlyChunkMember = membersWithSymbols.Any(
        pair => pair.Member is ISchemaValueMember { IsChunkMember: true } &&
                pair.BetterSymbol.Symbol is IPropertySymbol prop &&
                IsPartialProperty_(prop) &&
                prop.SetMethod == null);
    var implementsIChunks =
        containerSymbol.IsBinarySerializable() ||
        hasNonGenericIChunksInterface ||
        genericIChunksInterfaces.Count > 0 ||
        attrValueTypeSymbol != null ||
        preserveOrder ||
        hasPartialReadOnlyChunkMember;

    // Validate TTag match with explicit IChunks<TTag, TValueBase>.
    var hasIChunksTagMismatch = false;
    ITypeSymbol? explicitIfaceValueType = null;
    if (explicitGenericIChunks != null) {
      var ifaceTagType = explicitGenericIChunks.TypeArguments[0];
      explicitIfaceValueType = explicitGenericIChunks.TypeArguments[1];
      if (!hasInvalidTagType &&
          !DoesTagMatchInterfaceType_(tagKind, tagIntType, tagTypeSymbol, ifaceTagType)) {
        hasIChunksTagMismatch = true;
      }
    }

    var hasValueTypeMismatchWithExplicitInterface = false;
    if (explicitIfaceValueType != null &&
        attrValueTypeSymbol != null &&
        !SymbolEqualityComparer.Default.Equals(
            explicitIfaceValueType.WithNullableAnnotation(NullableAnnotation.None),
            attrValueTypeSymbol.WithNullableAnnotation(NullableAnnotation.None))) {
      hasValueTypeMismatchWithExplicitInterface = true;
    }

    string? endTagLiteral = null;
    var hasInvalidEndTag = false;
    var endTagArg = chunksAttrData.NamedArguments
                                  .FirstOrDefault(na => na.Key == nameof(ChunksAttribute.EndTag))
                                  .Value;
    if (!endTagArg.IsNull && endTagArg.Value != null) {
      var endStatus = UnionParser.ValidateTagConstant(
          endTagArg,
          tagTypeSymbol,
          tagKind,
          tagIntType);
      if (endStatus != UnionTagValidationStatus.VALID) {
        hasInvalidEndTag = true;
      } else {
        endTagLiteral = UnionParser.FormatTagLiteral(
            endTagArg,
            tagTypeSymbol,
            tagKind,
            tagIntType,
            containerSymbol);
      }
    }

    // Pre-parse chunk case and default members so we know all payload element symbols for ValueBase inference.
    var rawParsedMembers = new List<(
        ISchemaValueMember ValueMember,
        IBetterSymbol MemberSym,
        ITypeInfo TypeInfo,
        UnionTagValidationStatus TagStatus,
        string TagLiteral,
        bool IsDefault,
        bool IsRepeatableList,
        bool IsRawByteArray,
        bool IsChunkEntryByteArray,
        ITypeSymbol ElementTypeSymbol,
        ITypeSymbol ElementNonNullableSymbol,
        IMemberType ChunkValueType,
        (ITypeSymbol? TargetType, string QualifiedName, bool IsChild, bool IsStruct, bool IsValid, IMemberType? InlineMemberType) ParsedTarget,
        bool IsSupportedMemberType,
        bool IsPartialGetterOnly,
        bool IsExactIReadOnlyList,
        bool HasNonNullableSingleton,
        bool HasCombinedCaseAndDefault,
        bool HasDefaultWithoutSizeType,
        bool HasChunkEntryOnChunkCase,
        bool HasInvalidChunkEntryTagType,
        bool HasDisallowedByteArrayWithoutSize,
        string DeclaredPropertyTypeQualifiedName,
        string MemberAccessibility)>();

    var defaultCount = 0;
    foreach (var (member, memberSym, memberTypeInfo, _) in membersWithSymbols) {
      if (member is not ISchemaValueMember { IsChunkMember: true } valueMember ||
          memberTypeInfo == null) {
        continue;
      }

      var chunkAttrData =
          memberSym.Symbol.GetAttributeData<ChunkCaseAttribute>().FirstOrDefault();
      var hasCaseAttr = chunkAttrData != null;
      var hasDefaultAttr = memberSym.HasAttribute<ChunkDefaultAttribute>();
      if (!hasCaseAttr && !hasDefaultAttr) {
        continue;
      }

      if (hasDefaultAttr) {
        ++defaultCount;
      }

      var hasCombinedCaseAndDefault = hasCaseAttr && hasDefaultAttr;
      var isDefault = hasDefaultAttr && !hasCaseAttr;
      var hasDefaultWithoutSizeType =
          hasDefaultAttr && chunksAttr.SizeType == IntegerType.Undefined;

      var tagStatus = UnionTagValidationStatus.VALID;
      var tagLiteral = "default";
      if (hasCaseAttr && chunkAttrData!.ConstructorArguments.Length == 1) {
        var tagConstant = chunkAttrData.ConstructorArguments[0];
        tagStatus = UnionParser.ValidateTagConstant(
            tagConstant,
            tagTypeSymbol,
            tagKind,
            tagIntType);
        tagLiteral = UnionParser.FormatTagLiteral(
            tagConstant,
            tagTypeSymbol,
            tagKind,
            tagIntType,
            containerSymbol);
      } else if (hasCaseAttr) {
        continue;
      }

      var isRepeatableList = false;
      var isExactIReadOnlyList = false;
      ITypeSymbol elementTypeSymbol;
      IMemberType chunkValueType;
      if (valueMember.MemberType is ISequenceMemberType seqType &&
          memberTypeInfo is ISequenceTypeInfo seqInfo &&
          !IsRawByteArraySymbol_(memberTypeInfo.TypeSymbol)) {
        isExactIReadOnlyList =
            seqType.SequenceType == SequenceType.READ_ONLY_LIST &&
            IsExactIReadOnlyListSymbol_(memberTypeInfo.TypeSymbol);
        isRepeatableList = implementsIChunks
            ? isExactIReadOnlyList
            : seqType.SequenceType == SequenceType.MUTABLE_LIST;
        elementTypeSymbol = seqInfo.ElementTypeInfo.TypeSymbol;
        chunkValueType = seqType.ElementType;
      } else {
        elementTypeSymbol = memberTypeInfo.TypeSymbol;
        chunkValueType = valueMember.MemberType;
      }

      var elementNonNullableSymbol = elementTypeSymbol.AsNonNullable();
      var isRawByteArray = IsRawByteArraySymbol_(elementNonNullableSymbol);
      var isChunkEntryByteArray = IsChunkEntryByteArraySymbol_(
          elementNonNullableSymbol,
          out var entryTagTypeSymbol);

      var hasChunkEntryOnChunkCase = isChunkEntryByteArray && !hasDefaultAttr;
      var hasInvalidChunkEntryTagType =
          isChunkEntryByteArray &&
          !hasInvalidTagType &&
          entryTagTypeSymbol != null &&
          !DoesTagMatchInterfaceType_(tagKind, tagIntType, tagTypeSymbol, entryTagTypeSymbol);
      var hasDisallowedByteArrayWithoutSize =
          (isRawByteArray || isChunkEntryByteArray) &&
          chunksAttr.SizeType == IntegerType.Undefined;

      (ITypeSymbol? TargetType, string QualifiedName, bool IsChild, bool IsStruct, bool IsValid, IMemberType? InlineMemberType) parsedTarget;
      bool isSupportedMemberType;
      if (isRawByteArray || isChunkEntryByteArray) {
        var qualified = containerSymbol.GetQualifiedNameFromCurrentSymbol(elementNonNullableSymbol);
        parsedTarget = (
            elementNonNullableSymbol,
            qualified,
            false,
            isChunkEntryByteArray,
            !hasChunkEntryOnChunkCase &&
            !hasInvalidChunkEntryTagType &&
            !hasDisallowedByteArrayWithoutSize,
            null);
        isSupportedMemberType = parsedTarget.IsValid && !valueMember.IsSkipped;
      } else {
        parsedTarget = UnionParser.ParseTargetType_(
            elementTypeSymbol,
            elementNonNullableSymbol,
            declaredIsObject: true,
            memberSym,
            containerSymbol);
        isSupportedMemberType =
            (valueMember.MemberType is not ISequenceMemberType || isRepeatableList) &&
            parsedTarget.IsValid &&
            !valueMember.IsSkipped;
      }

      var isPartialGetterOnly = false;
      var hasNonNullableSingleton = false;
      var declaredPropTypeQualified = "";
      if (memberSym.Symbol is IPropertySymbol propSym) {
        isPartialGetterOnly =
            IsPartialProperty_(propSym) &&
            propSym.GetMethod != null &&
            propSym.SetMethod == null &&
            !propSym.IsRequired;

        declaredPropTypeQualified =
            containerSymbol.GetQualifiedNameFromCurrentSymbol(propSym.Type);
        if (propSym.Type is IArrayTypeSymbol &&
            propSym.Type.NullableAnnotation == NullableAnnotation.Annotated &&
            !declaredPropTypeQualified.EndsWith("?", StringComparison.Ordinal)) {
          declaredPropTypeQualified += "?";
        }

        if (!isRepeatableList &&
            (valueMember.MemberType is not ISequenceMemberType || isRawByteArray)) {
          hasNonNullableSingleton = elementTypeSymbol.IsValueType
              ? propSym.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
              : propSym.Type.NullableAnnotation == NullableAnnotation.NotAnnotated;
        }
      }

      var memberAcc = SymbolTypeUtil.AccessibilityToModifier(
          memberSym.Symbol.DeclaredAccessibility);
      if (string.IsNullOrEmpty(memberAcc)) {
        memberAcc = "public";
      }

      rawParsedMembers.Add((
          valueMember,
          memberSym,
          memberTypeInfo,
          tagStatus,
          tagLiteral,
          isDefault,
          isRepeatableList,
          isRawByteArray,
          isChunkEntryByteArray,
          elementTypeSymbol,
          elementNonNullableSymbol,
          chunkValueType,
          parsedTarget,
          isSupportedMemberType,
          isPartialGetterOnly,
          isExactIReadOnlyList,
          hasNonNullableSingleton,
          hasCombinedCaseAndDefault,
          hasDefaultWithoutSizeType,
          hasChunkEntryOnChunkCase,
          hasInvalidChunkEntryTagType,
          hasDisallowedByteArrayWithoutSize,
          declaredPropTypeQualified,
          memberAcc));
    }

    // Resolve TValueBase (Explicit IChunks<,> > [Chunks] ValueType > Inferred).
    var explicitValueType = explicitIfaceValueType ?? attrValueTypeSymbol;
    var hasInvalidValueType =
        explicitValueType != null && !IsValidValueBaseType_(explicitValueType);
    var hasInaccessibleValueType =
        explicitValueType != null &&
        !hasInvalidValueType &&
        !IsAtLeastAsAccessibleAs_(explicitValueType, containerSymbol);

    ITypeSymbol? resolvedValueBaseSymbol = null;
    if (explicitValueType != null && !hasInvalidValueType) {
      resolvedValueBaseSymbol = explicitValueType;
    } else if (implementsIChunks) {
      var payloadTypes = rawParsedMembers
                         .Where(m => m.IsSupportedMemberType)
                         .Select(m => m.ElementNonNullableSymbol)
                         .ToList();
      resolvedValueBaseSymbol = InferCommonValueBaseSymbol_(
          containerSymbol,
          payloadTypes);
    }

    var valueBaseQualifiedName = resolvedValueBaseSymbol != null
        ? FormatChunkTypeQualifiedName_(containerSymbol, resolvedValueBaseSymbol)
        : "object";

    var chunkEntries = new List<ChunkMemberEntry>();
    var hasEndTagCollisionWithChunkCase = false;
    foreach (var m in rawParsedMembers) {
      var hasNonPartialOrSetter = implementsIChunks && !m.IsPartialGetterOnly;
      var hasNonReadOnlyList =
          implementsIChunks &&
          m.ValueMember.MemberType is ISequenceMemberType &&
          !m.IsRawByteArray &&
          !m.IsExactIReadOnlyList;
      var hasNonNullableSingleton = implementsIChunks && m.HasNonNullableSingleton;
      var hasChunksNameCollision =
          implementsIChunks && m.ValueMember.Name == nameof(IChunks.Chunks);
      var hasIncompatibleValueBase =
          implementsIChunks &&
          m.IsSupportedMemberType &&
          resolvedValueBaseSymbol != null &&
          !hasInvalidValueType &&
          !UnionParser.IsAssignableTo_(
              m.ElementNonNullableSymbol,
              resolvedValueBaseSymbol);

      if (!m.IsDefault &&
          endTagLiteral != null &&
          m.TagStatus == UnionTagValidationStatus.VALID &&
          m.TagLiteral == endTagLiteral) {
        hasEndTagCollisionWithChunkCase = true;
      }

      var effectiveValueType =
          m.ChunkValueType is IStringType { LengthSourceType: not StringCountType.Unspecified }
              or IPrimitiveMemberType { UseAltFormat: true }
              or IPrimitiveMemberType { DynamicFormatNumberChain: not null }
              or IIntegerMemberType { DynamicFormatWidthChain: not null }
              or IFloatMemberType { FixedPoint: not null }
              or IKnownStructMemberType { IsColumnMajor: true }
              or IKnownStructMemberType {
                  NumberFormat: not (NumberType.Undefined or NumberType.Single)
              }
              or IKnownStructMemberType { DynamicFormatNumberChain: not null }
              ? m.ChunkValueType
              : m.ParsedTarget.InlineMemberType ?? m.ChunkValueType;

      chunkEntries.Add(new ChunkMemberEntry(
          MemberName: m.ValueMember.Name,
          TagLiteral: m.TagLiteral,
          IsRepeatableList: m.IsRepeatableList,
          IsNullable: m.ValueMember.MemberType.IsNullable,
          IsReadOnly: m.ValueMember.MemberType.IsReadOnly,
          ChunkValueType: effectiveValueType,
          NonNullableElementQualifiedName: m.ParsedTarget.QualifiedName,
          IsElementChild: m.ParsedTarget.IsChild,
          IsElementStruct: m.ParsedTarget.IsStruct,
          IsTagValid: m.TagStatus == UnionTagValidationStatus.VALID,
          IsSupportedMemberType: m.IsSupportedMemberType,
          MemberAccessibility: m.MemberAccessibility,
          DeclaredPropertyTypeQualifiedName: m.DeclaredPropertyTypeQualifiedName,
          IsDefault: m.IsDefault,
          IsRawByteArray: m.IsRawByteArray,
          IsChunkEntryByteArray: m.IsChunkEntryByteArray,
          HasNonPartialOrSetterInOrderedMode: hasNonPartialOrSetter,
          HasNonNullableSingletonInOrderedMode: hasNonNullableSingleton,
          HasNonReadOnlyListInOrderedMode: hasNonReadOnlyList,
          HasChunksNameCollision: hasChunksNameCollision,
          HasIncompatibleValueBase: hasIncompatibleValueBase,
          HasCombinedCaseAndDefault: m.HasCombinedCaseAndDefault,
          HasDefaultWithoutSizeType: m.HasDefaultWithoutSizeType,
          HasChunkEntryOnChunkCase: m.HasChunkEntryOnChunkCase,
          HasInvalidChunkEntryTagType: m.HasInvalidChunkEntryTagType,
          HasDisallowedByteArrayWithoutSize: m.HasDisallowedByteArrayWithoutSize));
    }

    return new ChunksModel(
        TagKind: tagKind,
        TagIntegerType: tagIntType,
        TagQualifiedName: tagQualifiedName,
        TagCharCount: chunksAttr.TagCharCount,
        SizeType: chunksAttr.SizeType,
        IncludedHeaderBytes: chunksAttr.IncludedHeaderBytes,
        EndTagLiteral: endTagLiteral,
        EndTagIncludesSize: chunksAttr.EndTagIncludesSize,
        Align: chunksAttr.Align,
        HasInvalidTagType: hasInvalidTagType,
        HasInvalidEndTag: hasInvalidEndTag,
        HasNonContiguousChunkMembers: hasNonContiguousChunkMembers,
        Chunks: chunkEntries.ToEquatableArray(),
        ImplementsIChunks: implementsIChunks,
        HasExplicitGenericIChunks: hasExplicitGenericIChunks,
        ValueBaseQualifiedName: valueBaseQualifiedName,
        HasDuplicateIChunksInterfaces: hasDuplicateIChunksInterfaces,
        HasIChunksTagMismatch: hasIChunksTagMismatch,
        HasInvalidValueType: hasInvalidValueType,
        HasValueTypeMismatchWithExplicitInterface: hasValueTypeMismatchWithExplicitInterface,
        HasInaccessibleValueType: hasInaccessibleValueType,
        HasEndTagCollisionWithChunkCase: hasEndTagCollisionWithChunkCase,
        HasMultipleChunkDefaults: defaultCount > 1);
  }

  private static bool IsRawByteArraySymbol_(ITypeSymbol symbol)
    => symbol.AsNonNullable() is IArrayTypeSymbol {
        Rank: 1,
        ElementType.SpecialType: SpecialType.System_Byte
    };

  private static bool IsChunkEntryByteArraySymbol_(
      ITypeSymbol symbol,
      out ITypeSymbol? tagTypeSymbol) {
    if (symbol.AsNonNullable() is INamedTypeSymbol {
            IsGenericType: true,
            Arity: 2,
            Name: nameof(ChunkEntry<int, int>)
        } named &&
        IsSchemaBinaryNamespace_(named) &&
        IsRawByteArraySymbol_(named.TypeArguments[1])) {
      tagTypeSymbol = named.TypeArguments[0];
      return true;
    }

    tagTypeSymbol = null;
    return false;
  }

  private static string FormatChunkTypeQualifiedName_(
      INamedTypeSymbol containerSymbol,
      ITypeSymbol typeSymbol) {
    var qualified = containerSymbol.GetQualifiedNameFromCurrentSymbol(typeSymbol);
    var dotIndex = qualified.IndexOf('.');
    if (dotIndex <= 0 || qualified.StartsWith("global::", StringComparison.Ordinal)) {
      return qualified;
    }

    var rootIdentifier = qualified.Substring(0, dotIndex);
    var ns = containerSymbol.ContainingNamespace;
    while (ns != null && !ns.IsGlobalNamespace) {
      if (ns.Name == rootIdentifier) {
        return $"global::{qualified}";
      }
      ns = ns.ContainingNamespace;
    }

    return qualified;
  }

  private static bool IsNonGenericIChunks_(INamedTypeSymbol iface)
    => iface.Arity == 0 &&
       iface.Name == nameof(IChunks) &&
       IsSchemaBinaryNamespace_(iface);

  private static bool IsGenericIChunks_(INamedTypeSymbol iface)
    => iface.IsGenericType &&
       iface.Arity == 2 &&
       iface.Name == nameof(IChunks) &&
       IsSchemaBinaryNamespace_(iface);

  private static bool IsSchemaBinaryNamespace_(INamedTypeSymbol symbol)
    => symbol.ContainingNamespace is {
        Name: "binary",
        ContainingNamespace: {
            Name: "schema",
            ContainingNamespace.IsGlobalNamespace: true
        }
    };

  private static bool IsExactIReadOnlyListSymbol_(ITypeSymbol symbol)
    => symbol is INamedTypeSymbol { IsGenericType: true } named &&
       named.OriginalDefinition.ToDisplayString() ==
       "System.Collections.Generic.IReadOnlyList<T>";

  private static bool IsPartialProperty_(IPropertySymbol propSymbol)
    => propSymbol.DeclaringSyntaxReferences.Any(
        r => r.GetSyntax() is PropertyDeclarationSyntax propDecl &&
             propDecl.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword)));

  private static bool DoesTagMatchInterfaceType_(
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      ITypeSymbol? attrTagTypeSymbol,
      ITypeSymbol ifaceTagType) {
    if (tagKind == SwitchTagKind.STRING) {
      return ifaceTagType.SpecialType == SpecialType.System_String;
    }

    if (tagKind == SwitchTagKind.ENUM) {
      return attrTagTypeSymbol != null &&
             SymbolEqualityComparer.Default.Equals(
                 attrTagTypeSymbol.AsNonNullable(),
                 ifaceTagType.AsNonNullable());
    }

    return WireTypeSymbolConverter.TryToIntegerType(ifaceTagType, out var ifaceIntType) &&
           ifaceIntType == tagIntType;
  }

  private static bool IsValidValueBaseType_(ITypeSymbol typeSymbol)
    => !typeSymbol.IsRefLikeType &&
       typeSymbol.TypeKind is not (TypeKind.Pointer or TypeKind.Error) &&
       typeSymbol.SpecialType != SpecialType.System_Void &&
       typeSymbol is not INamedTypeSymbol { IsUnboundGenericType: true };

  private static ITypeSymbol? InferCommonValueBaseSymbol_(
      INamedTypeSymbol containerSymbol,
      IReadOnlyList<ITypeSymbol> payloadTypes) {
    var distinct = new List<ITypeSymbol>();
    foreach (var t in payloadTypes) {
      if (!distinct.Any(d => SymbolEqualityComparer.Default.Equals(d, t))) {
        distinct.Add(t);
      }
    }

    if (distinct.Count == 0) {
      return null;
    }

    if (distinct.Count == 1) {
      return IsAtLeastAsAccessibleAs_(distinct[0], containerSymbol)
          ? distinct[0]
          : null;
    }

    // 1. Check deepest non-trivial shared base class.
    var first = distinct[0];
    if (first.TypeKind == TypeKind.Class) {
      var current = first;
      while (current != null &&
             current.SpecialType != SpecialType.System_Object) {
        if (IsAtLeastAsAccessibleAs_(current, containerSymbol) &&
            distinct.All(t => UnionParser.IsAssignableTo_(t, current))) {
          return current;
        }
        current = current.BaseType!;
      }
    }

    // 2. Find interfaces implemented by ALL payload types (including self if payload is an interface).
    var commonInterfaces = GetInterfacesIncludingSelf_(first)
                           .Where(i => IsAtLeastAsAccessibleAs_(i, containerSymbol) &&
                                       distinct.All(t => UnionParser.IsAssignableTo_(t, i)))
                           .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                           .ToList();

    if (commonInterfaces.Count > 0) {
      var maximalInterfaces = commonInterfaces
                              .Where(candidate =>
                                         !commonInterfaces.Any(
                                             other =>
                                                 !SymbolEqualityComparer.Default.Equals(
                                                     other,
                                                     candidate) &&
                                                 other.AllInterfaces.Any(
                                                     oi => SymbolEqualityComparer.Default.Equals(
                                                         oi,
                                                         candidate))))
                              .ToList();
      if (maximalInterfaces.Count == 1) {
        return maximalInterfaces[0];
      }
    }

    return null;
  }

  private static IEnumerable<INamedTypeSymbol> GetInterfacesIncludingSelf_(
      ITypeSymbol type) {
    if (type is INamedTypeSymbol { TypeKind: TypeKind.Interface } iface) {
      yield return iface;
    }
    foreach (var implemented in type.AllInterfaces) {
      yield return implemented;
    }
  }

  private static bool IsAtLeastAsAccessibleAs_(
      ITypeSymbol candidate,
      INamedTypeSymbol container)
    => GetEffectiveAccessibilityRank_(candidate) >=
       GetEffectiveAccessibilityRank_(container);

  private static int GetEffectiveAccessibilityRank_(ITypeSymbol symbol) {
    if (symbol is IArrayTypeSymbol array) {
      return GetEffectiveAccessibilityRank_(array.ElementType);
    }

    if (symbol.SpecialType != SpecialType.None) {
      return 5;
    }

    var min = 5;
    var current = symbol;
    while (current != null && current.Kind != SymbolKind.Namespace) {
      var rank = current.DeclaredAccessibility switch {
          Accessibility.Public               => 5,
          Accessibility.ProtectedOrInternal  => 4,
          Accessibility.Internal             => 3,
          Accessibility.Protected            => 2,
          Accessibility.ProtectedAndInternal => 1,
          Accessibility.NotApplicable        => 5,
          _                                  => 0,
      };
      if (rank < min) {
        min = rank;
      }
      current = current.ContainingType;
    }

    if (symbol is INamedTypeSymbol named) {
      foreach (var typeArg in named.TypeArguments) {
        var argRank = GetEffectiveAccessibilityRank_(typeArg);
        if (argRank < min) {
          min = argRank;
        }
      }
    }

    return min;
  }
}
