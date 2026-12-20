using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using schema.binary.parser;
using schema.binary.text;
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
            out _,
            out var tagTypeSymbol,
            out var tagTypeInfo)) {
      unionMemberType = null;
      return false;
    }

    var declaredTargetNonNullableType = memberTypeInfo.TypeSymbol.AsNonNullable();
    var declaredIsObject =
        declaredTargetNonNullableType.SpecialType == SpecialType.System_Object;

    var tagKind = ResolveTagKindFromSymbol_(tagTypeSymbol);
    var (cases, finalDefaultCase, validCaseConstants) = ParseSwitchCasesAndDefault_(
        memberBetterSymbol,
        declaredTargetNonNullableType,
        declaredIsObject,
        tagTypeSymbol,
        tagTypeInfo,
        tagIntType: IntegerType.Undefined,
        tagKind: tagKind,
        containerTypeSymbol);

    var (tagDisplayName, missingCases) = ComputeMissingClosedDomainCases_(
        tagTypeSymbol,
        tagKind,
        tagTypeInfo?.IsNullable ?? false,
        validCaseConstants,
        extraTagConstants: [],
        hasDefaultCase: finalDefaultCase != null,
        hasAnyValidCase: validCaseConstants.Count > 0);

    unionMemberType = new UnionMemberType(
        IsReadOnly: isReadOnly,
        IsNullable: isNullable,
        AccessChainToTag: accessChainToTag,
        IsTagReadOnly: tagTypeInfo.IsReadOnly,
        IsTagNullable: tagTypeInfo.IsNullable,
        Cases: cases,
        DefaultCase: finalDefaultCase,
        TagDisplayName: tagDisplayName,
        MissingCases: missingCases);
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
        : SchemaGeneratorUtil.GetTypeName(tagIntType.AsNumberType());

    var declaredElemNonNull = elementTypeInfo.TypeSymbol.AsNonNullable();
    var declaredIsObject =
        declaredElemNonNull.SpecialType == SpecialType.System_Object;

    var (cases, defaultCase, validCaseConstants) = ParseSwitchCasesAndDefault_(
        memberBetterSymbol,
        declaredElemNonNull,
        declaredIsObject,
        tagTypeSymbol,
        null,
        tagIntType,
        tagKind,
        containerTypeSymbol);

    var extraEndTags = new List<TypedConstant>();
    string? endTagLiteral = null;
    var hasInvalidEndTag = false;
    var endTagArg = inlineAttrData.NamedArguments
                                  .FirstOrDefault(na => na.Key == nameof(SwitchOnElementsAttribute.EndTag))
                                  .Value;
    if (!endTagArg.IsNull && endTagArg.Value != null) {
      var endStatus = ValidateTagConstant(
          endTagArg,
          tagTypeSymbol,
          tagKind,
          tagIntType);
      if (endStatus != UnionTagValidationStatus.VALID) {
        hasInvalidEndTag = true;
      } else {
        extraEndTags.Add(endTagArg);
        endTagLiteral = FormatTagLiteral(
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
          ValidateTagConstant(sentinelConst, tagTypeSymbol, tagKind, tagIntType) ==
          UnionTagValidationStatus.VALID) {
        extraEndTags.Add(sentinelConst);
      }
    }

    var (tagDisplayName, missingCases) = ComputeMissingClosedDomainCases_(
        tagTypeSymbol,
        tagKind,
        isTagNullable: false,
        validCaseConstants,
        extraEndTags,
        hasDefaultCase: defaultCase != null,
        hasAnyValidCase: validCaseConstants.Count > 0);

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
        MissingCases: missingCases);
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

  public static (EquatableArray<UnionCaseModel> Cases, UnionCaseModel? DefaultCase, IReadOnlyList<TypedConstant> ValidCaseConstants)
      ParseSwitchCasesAndDefault_(
          IBetterSymbol memberBetterSymbol,
          ITypeSymbol declaredTargetNonNullableType,
          bool declaredIsObject,
          ITypeSymbol? tagTypeSymbol,
          ITypeInfo? tagTypeInfo,
          IntegerType tagIntType,
          SwitchTagKind tagKind,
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
    UnionCaseModel? parsedDefaultCase = null;
    ITypeSymbol? parsedDefaultTargetType = null;

    foreach (var attributeData in memberBetterSymbol.Symbol.GetAttributes()) {
      if (attributeData.AttributeClass == null) {
        continue;
      }

      if (attributeData.AttributeClass.IsType<SwitchDefaultAttribute>()) {
        if (attributeData.ConstructorArguments.Length != 1) {
          continue;
        }

        var defaultTargetConst = attributeData.ConstructorArguments[0];
        if (defaultTargetConst.IsNull || defaultTargetConst.Value == null) {
          parsedDefaultCase = new UnionCaseModel(
              TagLiteral: "",
              IsNullCase: true,
              NonNullableTargetQualifiedName: "",
              IsTargetChild: false,
              IsTargetStruct: false,
              IsTargetValid: true);
          parsedDefaultTargetType = null;
        } else if (defaultTargetConst.Value is ITypeSymbol defaultTargetSymbol) {
          var parsedTarget = ParseTargetType_(
              defaultTargetSymbol,
              declaredTargetNonNullableType,
              declaredIsObject,
              memberBetterSymbol,
              containerTypeSymbol);
          parsedDefaultTargetType = parsedTarget.NonNullableSymbol;
          var usesReadNewOnly = UsesStaticReadNewOnly_(parsedTarget.NonNullableSymbol);
          parsedDefaultCase = new UnionCaseModel(
              TagLiteral: "",
              IsNullCase: false,
              NonNullableTargetQualifiedName: parsedTarget.QualifiedName,
              IsTargetChild: parsedTarget.IsChild,
              IsTargetStruct: parsedTarget.IsStruct,
              IsTargetValid: parsedTarget.IsValid,
              InlineMemberType: parsedTarget.InlineMemberType,
              ImplementsInstanceRead: !usesReadNewOnly,
              HasStaticReadNew: usesReadNewOnly ||
                                (parsedTarget.NonNullableSymbol.IsBinaryDeserializable() &&
                                 (parsedTarget.NonNullableSymbol.HasAttribute<BinarySchemaAttribute>() ||
                                  parsedTarget.NonNullableSymbol.ImplementsGenericBinaryDeserializable())));
        }
        continue;
      }

      if (!attributeData.AttributeClass.IsType<SwitchCaseAttribute>() ||
          attributeData.ConstructorArguments.Length != 2) {
        continue;
      }

      var tagConstant = attributeData.ConstructorArguments[0];
      var targetConstant = attributeData.ConstructorArguments[1];

      var tagValidationStatus = ValidateTagConstant(
          tagConstant,
          tagTypeSymbol,
          tagKind,
          effectiveTagIntType,
          tagTypeInfo?.IsNullable ?? false);
      if (tagValidationStatus == UnionTagValidationStatus.VALID) {
        validCaseConstants.Add(tagConstant);
      }
      var tagLiteral = FormatTagLiteral(
          tagConstant,
          tagTypeSymbol,
          tagKind,
          effectiveTagIntType,
          containerTypeSymbol);

      if (targetConstant.IsNull || targetConstant.Value == null) {
        parsedCases.Add((null, new UnionCaseModel(
            TagLiteral: tagLiteral,
            IsNullCase: true,
            NonNullableTargetQualifiedName: "",
            IsTargetChild: false,
            IsTargetStruct: false,
            IsTargetValid: true,
            TagValidationStatus: tagValidationStatus)));
        continue;
      }

      if (targetConstant.Value is not ITypeSymbol targetTypeSymbol) {
        continue;
      }

      var caseTarget = ParseTargetType_(
          targetTypeSymbol,
          declaredTargetNonNullableType,
          declaredIsObject,
          memberBetterSymbol,
          containerTypeSymbol);
      var caseUsesReadNewOnly = UsesStaticReadNewOnly_(caseTarget.NonNullableSymbol);
      parsedCases.Add((caseTarget.NonNullableSymbol, new UnionCaseModel(
          TagLiteral: tagLiteral,
          IsNullCase: false,
          NonNullableTargetQualifiedName: caseTarget.QualifiedName,
          IsTargetChild: caseTarget.IsChild,
          IsTargetStruct: caseTarget.IsStruct,
          IsTargetValid: caseTarget.IsValid,
          TagValidationStatus: tagValidationStatus,
          InlineMemberType: caseTarget.InlineMemberType,
          ImplementsInstanceRead: !caseUsesReadNewOnly,
          HasStaticReadNew: caseUsesReadNewOnly ||
                            (caseTarget.NonNullableSymbol.IsBinaryDeserializable() &&
                             (caseTarget.NonNullableSymbol.HasAttribute<BinarySchemaAttribute>() ||
                              caseTarget.NonNullableSymbol.ImplementsGenericBinaryDeserializable())))));
    }

    var allWriteOrderInput = parsedDefaultCase != null
        ? parsedCases.Append((parsedDefaultTargetType, parsedDefaultCase)).ToList()
        : parsedCases;
    var orderedAll = ComputeWriteOrders_(allWriteOrderInput);
    var cases = orderedAll.Take(parsedCases.Count).ToEquatableArray();
    var finalDefaultCase = parsedDefaultCase != null
        ? orderedAll[parsedCases.Count]
        : null;
    return (cases, finalDefaultCase, validCaseConstants);
  }

  private static (string TagDisplayName, EquatableArray<string> MissingCases)
      ComputeMissingClosedDomainCases_(
          ITypeSymbol? tagTypeSymbol,
          SwitchTagKind tagKind,
          bool isTagNullable,
          IReadOnlyList<TypedConstant> validCaseConstants,
          IReadOnlyList<TypedConstant> extraTagConstants,
          bool hasDefaultCase,
          bool hasAnyValidCase) {
    if (hasDefaultCase || !hasAnyValidCase || tagTypeSymbol == null) {
      return ("", EquatableArray<string>.Empty);
    }

    var unwrapped = tagTypeSymbol.AsNonNullable();
    var allValid = validCaseConstants.Concat(extraTagConstants).ToArray();
    var hasNullCase = validCaseConstants.Any(c => c.IsNull || c.Value == null);

    if (tagKind == SwitchTagKind.ENUM &&
        unwrapped.IsEnum(out var enumUnderlying) &&
        !unwrapped.HasAttribute<FlagsAttribute>()) {
      var coveredKeys = new HashSet<ulong>();
      foreach (var c in allValid) {
        if (!c.IsNull &&
            TryGetEnumConstantKey_(c.Value, enumUnderlying, out var key)) {
          coveredKeys.Add(key);
        }
      }

      var missing = new List<string>();
      var seenMissingKeys = new HashSet<ulong>();
      foreach (var enumField in unwrapped.GetMembers().OfType<IFieldSymbol>()) {
        if (!enumField.HasConstantValue ||
            !TryGetEnumConstantKey_(enumField.ConstantValue, enumUnderlying, out var fieldKey)) {
          continue;
        }

        if (!coveredKeys.Contains(fieldKey) && seenMissingKeys.Add(fieldKey)) {
          missing.Add(enumField.Name);
        }
      }

      if (isTagNullable && !hasNullCase) {
        missing.Add("null");
      }

      var displayName = unwrapped.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
      return (displayName + (isTagNullable ? "?" : ""), missing.ToEquatableArray());
    }

    if (unwrapped.SpecialType == SpecialType.System_Boolean) {
      var hasFalse = false;
      var hasTrue = false;
      foreach (var c in allValid) {
        if (!c.IsNull && c.Value is bool b) {
          if (b) {
            hasTrue = true;
          } else {
            hasFalse = true;
          }
        }
      }

      var missing = new List<string>();
      if (!hasFalse) {
        missing.Add("false");
      }
      if (!hasTrue) {
        missing.Add("true");
      }
      if (isTagNullable && !hasNullCase) {
        missing.Add("null");
      }

      return (isTagNullable ? "bool?" : "bool", missing.ToEquatableArray());
    }

    return ("", EquatableArray<string>.Empty);
  }

  private static bool TryGetEnumConstantKey_(
      object? value,
      IntegerType underlyingType,
      out ulong key) {
    if (value == null) {
      key = 0;
      return false;
    }

    if (underlyingType == IntegerType.UInt64 || value is ulong) {
      key = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
      return true;
    }

    key = unchecked((ulong) Convert.ToInt64(value, CultureInfo.InvariantCulture));
    return true;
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
                       IsAssignableTo_(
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

    if (new TypeInfoParser().ParseTypeSymbol(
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

  private static UnionCaseModel[] ComputeWriteOrders_(
      IReadOnlyList<(ITypeSymbol? Type, UnionCaseModel Model)> parsedCases) {
    var count = parsedCases.Count;
    var writeOrders = new int[count];
    var placed = new bool[count];
    var nextOrder = 0;

    while (nextOrder < count) {
      var chosenIndex = -1;
      for (var i = 0; i < count; ++i) {
        if (placed[i]) {
          continue;
        }

        var candidateType = parsedCases[i].Type;
        if (candidateType == null) {
          chosenIndex = i;
          break;
        }

        // Choose the first unplaced case that has no unplaced derived subtype.
        var hasDerived = false;
        for (var j = 0; j < count; ++j) {
          if (i == j || placed[j]) {
            continue;
          }

          var otherType = parsedCases[j].Type;
          if (otherType != null &&
              !SymbolEqualityComparer.Default.Equals(otherType, candidateType) &&
              IsAssignableTo_(otherType, candidateType)) {
            hasDerived = true;
            break;
          }
        }

        if (!hasDerived) {
          chosenIndex = i;
          break;
        }
      }

      if (chosenIndex == -1) {
        for (var i = 0; i < count; ++i) {
          if (!placed[i]) {
            chosenIndex = i;
            break;
          }
        }
      }

      placed[chosenIndex] = true;
      writeOrders[chosenIndex] = nextOrder++;
    }

    var result = new UnionCaseModel[count];
    for (var i = 0; i < count; ++i) {
      result[i] = parsedCases[i].Model with { WriteOrderIndex = writeOrders[i] };
    }
    return result;
  }

  internal static bool IsAssignableTo_(
      ITypeSymbol sourceType,
      ITypeSymbol targetType) {
    if (targetType.SpecialType == SpecialType.System_Object) {
      return true;
    }

    if (SymbolEqualityComparer.Default.Equals(sourceType, targetType)) {
      return true;
    }

    if (sourceType.AllInterfaces.Any(
            i => SymbolEqualityComparer.Default.Equals(i, targetType))) {
      return true;
    }

    var baseType = sourceType.BaseType;
    while (baseType != null) {
      if (SymbolEqualityComparer.Default.Equals(baseType, targetType)) {
        return true;
      }
      baseType = baseType.BaseType;
    }

    return false;
  }

  public static UnionTagValidationStatus ValidateTagConstant(
      TypedConstant tagConstant,
      ITypeSymbol? tagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      bool isTagNullable = false) {
    if (tagConstant.IsNull || tagConstant.Value == null) {
      return isTagNullable
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.NULL_ON_NON_NULLABLE;
    }

    var unwrappedTagType = tagTypeSymbol?.AsNonNullable();
    var valueType = tagConstant.Type?.AsNonNullable();
    if (valueType == null) {
      return UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (tagKind == SwitchTagKind.ENUM && unwrappedTagType != null) {
      return SymbolEqualityComparer.Default.Equals(valueType, unwrappedTagType)
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (valueType.TypeKind == TypeKind.Enum) {
      return UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (tagKind == SwitchTagKind.STRING) {
      return tagConstant.Value is string
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (unwrappedTagType != null) {
      switch (unwrappedTagType.SpecialType) {
        case SpecialType.System_Boolean:
          return tagConstant.Value is bool
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_Char:
          return tagConstant.Value is char
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_String:
          return tagConstant.Value is string
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_Single:
          return tagConstant.Value is float
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_Double:
          return tagConstant.Value is double
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
      }
    }

    if (unwrappedTagType == null &&
        tagIntType is IntegerType.Int24 or IntegerType.UInt24) {
      if (valueType.SpecialType is not (SpecialType.System_SByte
                                     or SpecialType.System_Byte
                                     or SpecialType.System_Int16
                                     or SpecialType.System_UInt16
                                     or SpecialType.System_Int32
                                     or SpecialType.System_UInt32
                                     or SpecialType.System_Int64
                                     or SpecialType.System_UInt64)) {
        return UnionTagValidationStatus.TYPE_MISMATCH;
      }

      if (tagConstant.Value is ulong ul24) {
        var fits = tagIntType == IntegerType.Int24
            ? ul24 <= 8388607
            : ul24 <= 16777215;
        return fits ? UnionTagValidationStatus.VALID : UnionTagValidationStatus.OUT_OF_RANGE;
      }

      var signed24 = Convert.ToInt64(tagConstant.Value, CultureInfo.InvariantCulture);
      var fits24 = tagIntType == IntegerType.Int24
          ? signed24 is >= -8388608 and <= 8388607
          : signed24 is >= 0 and <= 16777215;
      return fits24 ? UnionTagValidationStatus.VALID : UnionTagValidationStatus.OUT_OF_RANGE;
    }

    var targetSpecialType =
        unwrappedTagType?.SpecialType is { } sp && sp != SpecialType.None
            ? sp
            : tagIntType.AsPrimitiveType().GetUnderlyingPrimitiveType() switch {
                SchemaPrimitiveType.SByte  => SpecialType.System_SByte,
                SchemaPrimitiveType.Byte   => SpecialType.System_Byte,
                SchemaPrimitiveType.Int16  => SpecialType.System_Int16,
                SchemaPrimitiveType.UInt16 => SpecialType.System_UInt16,
                SchemaPrimitiveType.Int32  => SpecialType.System_Int32,
                SchemaPrimitiveType.UInt32 => SpecialType.System_UInt32,
                SchemaPrimitiveType.Int64  => SpecialType.System_Int64,
                SchemaPrimitiveType.UInt64 => SpecialType.System_UInt64,
                _                          => SpecialType.None,
            };

    if (targetSpecialType is SpecialType.System_SByte
                          or SpecialType.System_Byte
                          or SpecialType.System_Int16
                          or SpecialType.System_UInt16
                          or SpecialType.System_Int32
                          or SpecialType.System_UInt32
                          or SpecialType.System_Int64
                          or SpecialType.System_UInt64) {
      if (valueType.SpecialType == targetSpecialType) {
        return UnionTagValidationStatus.VALID;
      }

      if (valueType.SpecialType is not (SpecialType.System_SByte
                                     or SpecialType.System_Byte
                                     or SpecialType.System_Int16
                                     or SpecialType.System_UInt16
                                     or SpecialType.System_Int32
                                     or SpecialType.System_UInt32
                                     or SpecialType.System_Int64
                                     or SpecialType.System_UInt64)) {
        return UnionTagValidationStatus.TYPE_MISMATCH;
      }

      return FitsInTargetIntegerRange_(
          tagConstant.Value,
          targetSpecialType)
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.OUT_OF_RANGE;
    }

    return UnionTagValidationStatus.TYPE_MISMATCH;
  }

  private static bool FitsInTargetIntegerRange_(
      object value,
      SpecialType targetSpecialType) {
    if (value is ulong ul) {
      return targetSpecialType switch {
          SpecialType.System_SByte  => ul <= (ulong) sbyte.MaxValue,
          SpecialType.System_Byte   => ul <= byte.MaxValue,
          SpecialType.System_Int16  => ul <= (ulong) short.MaxValue,
          SpecialType.System_UInt16 => ul <= ushort.MaxValue,
          SpecialType.System_Int32  => ul <= int.MaxValue,
          SpecialType.System_UInt32 => ul <= uint.MaxValue,
          SpecialType.System_Int64  => ul <= long.MaxValue,
          SpecialType.System_UInt64 => true,
          _ => false,
      };
    }

    var signedVal = Convert.ToInt64(value, CultureInfo.InvariantCulture);
    return targetSpecialType switch {
        SpecialType.System_SByte  => signedVal is >= sbyte.MinValue and <= sbyte.MaxValue,
        SpecialType.System_Byte   => signedVal is >= byte.MinValue and <= byte.MaxValue,
        SpecialType.System_Int16  => signedVal is >= short.MinValue and <= short.MaxValue,
        SpecialType.System_UInt16 => signedVal is >= ushort.MinValue and <= ushort.MaxValue,
        SpecialType.System_Int32  => signedVal is >= int.MinValue and <= int.MaxValue,
        SpecialType.System_UInt32 => signedVal is >= uint.MinValue and <= uint.MaxValue,
        SpecialType.System_Int64  => true,
        SpecialType.System_UInt64 => signedVal >= 0,
        _ => false,
    };
  }

  public static string FormatTagLiteral(
      TypedConstant tagConstant,
      ITypeSymbol? tagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      INamedTypeSymbol containerTypeSymbol) {
    if (tagConstant.IsNull || tagConstant.Value == null) {
      return "null";
    }

    var unwrappedTagType = tagTypeSymbol?.AsNonNullable();
    if (tagKind == SwitchTagKind.ENUM && unwrappedTagType != null) {
      var enumQualifiedName =
          containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(unwrappedTagType);
      var numericText = tagConstant.Value is IFormattable formattable
          ? formattable.ToString(null, CultureInfo.InvariantCulture)
          : tagConstant.Value.ToString() ?? "0";
      return numericText.StartsWith("-", StringComparison.Ordinal)
          ? $"({enumQualifiedName}) ({numericText})"
          : $"({enumQualifiedName}) {numericText}";
    }

    return tagConstant.Value switch {
        string strVal => SymbolDisplay.FormatLiteral(strVal, quote: true),
        char chVal => SymbolDisplay.FormatLiteral(chVal, quote: true),
        bool boolVal => boolVal ? "true" : "false",
        _ => FormatNumericTagLiteral_(
            tagConstant.Value,
            tagIntType != IntegerType.Undefined
                ? tagIntType.AsPrimitiveType().GetUnderlyingPrimitiveType()
                : tagTypeSymbol?.AsNonNullable().IsPrimitive(out var sp) == true
                    ? sp
                    : SchemaPrimitiveType.Undefined),
    };
  }

  private static string FormatNumericTagLiteral_(
      object value,
      SchemaPrimitiveType primitiveType) {
    var text = value is IFormattable formattable
        ? formattable.ToString(null, CultureInfo.InvariantCulture)
        : value.ToString() ?? "0";
    var wrappedText = text.StartsWith("-", StringComparison.Ordinal)
        ? $"({text})"
        : text;

    return primitiveType switch {
        SchemaPrimitiveType.SByte  => $"(sbyte) {wrappedText}",
        SchemaPrimitiveType.Byte   => $"(byte) {wrappedText}",
        SchemaPrimitiveType.Int16  => $"(short) {wrappedText}",
        SchemaPrimitiveType.UInt16 => $"(ushort) {wrappedText}",
        SchemaPrimitiveType.Int32  => text,
        SchemaPrimitiveType.UInt32 => $"(uint) {wrappedText}",
        SchemaPrimitiveType.Int64  => $"(long) {wrappedText}",
        SchemaPrimitiveType.UInt64 => $"(ulong) {wrappedText}",
        SchemaPrimitiveType.Single => value is float f
            ? $"{f.ToString("R", CultureInfo.InvariantCulture)}f"
            : $"(float) {wrappedText}",
        SchemaPrimitiveType.Double => value is double d
            ? d.ToString("R", CultureInfo.InvariantCulture)
            : $"(double) {wrappedText}",
        _ => text,
    };
  }
}

