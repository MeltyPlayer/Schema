using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.analysis;
using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.parser.asserts;
using schema.binary.steps;
using schema.binary.validators;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary;

public class BinarySchemaContainerParser : IBinarySchemaContainerParser {
  public static BinarySchemaContainerParser Instance { get; } = new();

  public IBinarySchemaContainer StubContainer(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol)
    => StubContainer_(
        containerBetterSymbol.TypedSymbol,
        containerBetterSymbol.DiagnosticModels.ToEquatableArray(),
        suppressGeneration: false);

  internal IBinarySchemaContainer StubContainer(
      INamedTypeSymbol containerSymbol,
      EquatableArray<DiagnosticModel> diagnostics)
    => StubContainer_(
        containerSymbol,
        diagnostics,
        suppressGeneration: false);

  private static BinarySchemaContainer StubContainer_(
      INamedTypeSymbol containerSymbol,
      EquatableArray<DiagnosticModel> diagnostics,
      bool suppressGeneration) {
    bool needsRead = false;
    bool needsWrite = false;
    if (!suppressGeneration) {
      var preReadNew = ReadNewParser.AnalyzePreMemberParse(containerSymbol);
      needsRead = preReadNew.NeedsRead;
      GetWriteNeeds_(containerSymbol, out needsWrite);
    }
    return new BinarySchemaContainer(
        DiagnosticModels: diagnostics,
        Type: TypeDeclarationModel.FromSymbol(containerSymbol),
        NeedsRead: needsRead,
        NeedsWrite: needsWrite,
        Members: EquatableArray<ISchemaMember>.Empty,
        HasBasePositionScope: false,
        Endianness: null,
        AlignEnd: null,
        PadEnd: null,
        EmitDeferred: EquatableArray<EmitDeferredModel>.Empty,
        ContainerProvides: EquatableArray<ProvideModel>.Empty,
        InjectedMembers: EquatableArray<InjectMemberModel>.Empty,
        IsPubliclyAccessible: IsPubliclyAccessible_(containerSymbol),
        IsValueType: containerSymbol.IsValueType,
        ChildOfParentTypeName: null);
  }

  private static bool IsPubliclyAccessible_(INamedTypeSymbol symbol) {
    if (symbol.DeclaredAccessibility != Accessibility.Public) {
      return false;
    }

    for (var cur = symbol.ContainingType; cur != null; cur = cur.ContainingType) {
      if (cur.DeclaredAccessibility is not (Accessibility.Public
                                        or Accessibility.Protected
                                        or Accessibility.ProtectedOrInternal)) {
        return false;
      }
    }

    return true;
  }

  public IBinarySchemaContainer ParseContainer(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    if (containerSymbol.HasAttribute<BitFieldSchemaAttribute>()) {
      // BitFieldParser already reports BITFIELD_CANNOT_COMBINE_WITH_BINARY_SCHEMA_RULE.
      return StubContainer_(
          containerSymbol,
          containerBetterSymbol.DiagnosticModels.ToEquatableArray(),
          suppressGeneration: true);
    }

    var preReadNew = ReadNewParser.AnalyzePreMemberParse(containerSymbol);
    var needsRead = preReadNew.NeedsRead;
    GetWriteNeeds_(containerSymbol, out var needsWrite);

    INamedTypeSymbol? parentSymbol = null;
    if (containerSymbol.IsChild(out parentSymbol)) {
      if (!parentSymbol.IsInterface() &&
          !parentSymbol.IsAbstractClass() &&
          !parentSymbol.IsAtLeastAsBinaryConvertibleAs(containerSymbol)) {
        containerBetterSymbol.ReportDiagnostic(
            Rules.ParentBinaryConvertabilityMustSatisfyChild);
      }
    }

    var hasPositionOrigin =
        containerSymbol.HasAttribute<BasePositionScopeAttribute>();
    var containerEndianness =
        new EndiannessParser().ParseContainerEndianness(containerBetterSymbol);
    var alignEndAttribute = containerBetterSymbol.GetAttribute<AlignEndAttribute>();
    AlignEndModel? alignEnd = null;
    if (alignEndAttribute != null) {
      IMemberReference? alignEndOtherMember = null;
      if (alignEndAttribute.OtherMemberName != null &&
          new MemberReferenceResolver(
                  containerBetterSymbol,
                  containerBetterSymbol,
                  "")
              .TryGetOtherMemberRelativeToContainer(
                  alignEndAttribute.OtherMemberName,
                  out alignEndOtherMember,
                  assertOrder: false)) {
        alignEnd = new AlignEndModel(
            alignEndAttribute.Method,
            alignEndAttribute.ConstAlign,
            alignEndOtherMember,
            alignEndAttribute.FillByte);
      } else if (alignEndAttribute.OtherMemberName == null) {
        alignEnd = new AlignEndModel(
            alignEndAttribute.Method,
            alignEndAttribute.ConstAlign,
            FillByte: alignEndAttribute.FillByte);
      }
    }
    var padEndAttr = containerBetterSymbol.GetAttribute<PadEndAttribute>();
    var padEnd = padEndAttr?.Count;
    var padEndFillByte = padEndAttr?.FillByte ?? 0;
    var fixedSize = FixedSizeAndSkipParser.ParseFixedSize(
        containerBetterSymbol,
        containerBetterSymbol,
        "",
        isContainer: true,
        needsWrite,
        preReadNew.UsesReadNewConstruction);
    var hasGenerateStructOfArraysAttr =
        containerSymbol.HasAttribute<GenerateStructOfArraysAttribute>();
    var emitDeferred = ParseEmitAtEndDeferredModels_(containerSymbol);

    var staticContainerEndianness =
        containerEndianness is { Kind: EndiannessBindingKind.STATIC }
            ? containerEndianness.StaticEndianness
            : (Endianness?) null;
    var containerProvides = ParseProvideModels_(containerSymbol);
    var containerExpectations = ParseExpectations_(
        containerBetterSymbol,
        staticContainerEndianness);
    var parsedMembers =
        TypeInfoParser.Instance
            .ParseMembers(
                containerSymbol,
                preReadNew.TreatInitOnlyAsWritable,
                preReadNew.CtorCandidateMemberNames)
            .ToArray();

    var switchTagMember = SwitchTagParser.ParseContainerSwitchTag(containerSymbol, preReadNew);
    var switchTagMemberNames = SwitchTagParser.CollectSwitchTagMemberNames(containerSymbol);

    var pureDiCtor = !preReadNew.UsesReadNewConstruction
        ? DiConstructorParser.TryParsePureContainerDiConstructor(containerSymbol)
        : null;
    var containerDiCtor = preReadNew.UsesReadNewConstruction
        ? null
        : pureDiCtor;
    var primaryCtorInjectedParams =
        DiConstructorParser.GetPrimaryCtorInjectedParams(containerSymbol);

    var membersWithSymbols =
        new List<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)>();
    var seenChunkMember = false;
    var hasNonContiguousChunkMembers = false;
    var injectedMembers = new List<InjectMemberModel>();

    foreach (var parsedMember in parsedMembers) {
      var (parseStatus, memberSymbol, _, memberTypeInfo) = parsedMember;
      if (parseStatus ==
          TypeInfoParser.ParseStatus.NOT_A_FIELD_OR_PROPERTY_OR_METHOD) {
        continue;
      }

      if (memberSymbol is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      var memberBetterSymbol = containerBetterSymbol.GetMember(memberSymbol);

      if (memberSymbol is IMethodSymbol methodSymbol) {
        var hasRunAtReadTimeAttribute =
            memberBetterSymbol.HasAttribute<RLogicAttribute>();
        var hasRunAtWriteTimeAttribute =
            memberBetterSymbol.HasAttribute<WLogicAttribute>();
        if (hasRunAtReadTimeAttribute || hasRunAtWriteTimeAttribute) {
          var methodEmitDeferred = hasRunAtWriteTimeAttribute
              ? ParseEmitAtDeferredModels_(methodSymbol)
              : EquatableArray<EmitDeferredModel>.Empty;
          var methodMarkLabels = ParseMarkLabelKeys_(methodSymbol);
          membersWithSymbols.Add((
              new SchemaMethodMember(
                  methodSymbol.Name,
                  IsReadLogic: hasRunAtReadTimeAttribute &&
                               methodSymbol.Parameters.Length == 1 &&
                               methodSymbol.Parameters[0].Type.IsType<IBinaryReader>(),
                  IsWriteLogic: hasRunAtWriteTimeAttribute &&
                                methodSymbol.Parameters.Length == 1 &&
                                methodSymbol.Parameters[0].Type.IsType<IBinaryWriter>(),
                  EmitDeferredBefore: methodEmitDeferred,
                  MarkLabels: methodMarkLabels),
              memberBetterSymbol,
              null,
              null));
        }

        continue;
      }

      if (memberSymbol.HasAttribute<InjectFromContextAttribute>() ||
          (memberSymbol is IPropertySymbol { SetMethod.IsInitOnly: true } &&
           primaryCtorInjectedParams.ContainsKey(memberSymbol.Name))) {
        primaryCtorInjectedParams.TryGetValue(memberSymbol.Name, out var matchingParam);
        injectedMembers.Add(
            ParseInjectMember_(
                containerSymbol,
                memberSymbol,
                parsedMember.Item3,
                preReadNew,
                matchingParam));
        continue;
      }

      var memberProvides = ParseProvideModels_(memberSymbol);
      var provideRequiresNullCheck =
          CanTypeSymbolBeNull_(parsedMember.Item3);

      var isSkipped =
          memberBetterSymbol.HasAttribute<IgnoreAttribute>() ||
          memberBetterSymbol.HasAttribute<SwitchTagAttribute>() ||
          switchTagMemberNames.Contains(memberSymbol.Name) ||
          (memberSymbol.Name == nameof(IChildOf<IBinaryConvertible>.Parent) &&
           parentSymbol != null) ||
          (containerSymbol.IsIndexed() &&
           memberSymbol.Name == nameof(IIndexed.Index));

      var boundAttributes = !isSkipped
          ? new BoundMemberAttributes(containerBetterSymbol, memberBetterSymbol)
          : null;
      var field = !isSkipped
          ? ParseNonSkippedField_(
              containerBetterSymbol,
              containerSymbol,
              memberBetterSymbol,
              boundAttributes!,
              parsedMember,
              memberProvides,
              provideRequiresNullCheck,
              staticContainerEndianness,
              needsWrite,
              preReadNew.UsesReadNewConstruction)
          : ParseSkippedField_(
              containerSymbol,
              memberBetterSymbol,
              parsedMember,
              memberProvides,
              provideRequiresNullCheck,
              staticContainerEndianness);

      if (field != null) {
        if (field is ISchemaValueMember { IsSkipped: false } vm) {
          if (vm.IsChunkMember) {
            seenChunkMember = true;
          } else if (seenChunkMember) {
            hasNonContiguousChunkMembers = true;
          }
        }
        membersWithSymbols.Add((field, memberBetterSymbol, memberTypeInfo, boundAttributes));
      }
    }

    var chunks = ChunksParser.Parse(
        containerBetterSymbol,
        membersWithSymbols,
        hasNonContiguousChunkMembers);

    var containerTransform =
        ExtensionFeatureParsers.ParseTransform(
            containerBetterSymbol,
            containerSymbol,
            usesReadNewConstruction: preReadNew.UsesReadNewConstruction);
    var containerAssertMethods =
        ExtensionFeatureParsers.ParseAssertMethods(
            containerBetterSymbol,
            containerSymbol,
            null);

    var readNewModel = ReadNewParser.FinalizeAndBuildModel(
        containerBetterSymbol,
        preReadNew,
        membersWithSymbols.Select(pair => pair.Member).ToArray(),
        injectedMembers,
        containerProvides.Count,
        switchTagMember,
        pureDiCtor);

    MarkSelfRelativeCapturePositions_(membersWithSymbols);
    ValidateContainerAndMembers_(
        containerBetterSymbol,
        membersWithSymbols);
    ChunksValidator.ValidateContainer(containerBetterSymbol, chunks, membersWithSymbols);
    ExtensionFeatureValidators.ValidateContainer(
        containerBetterSymbol,
        containerTransform,
        containerAssertMethods,
        readNewModel,
        containerDiCtor);

    EvaluateBaseSpanInheritance_(
        containerSymbol,
        containerBetterSymbol.SymbolCache,
        this,
        out var hasBaseCustomOrIneligibleSchema,
        out var baseHidesSpanRead,
        out var baseHidesSpanWrite);

    var container = new BinarySchemaContainer(
        DiagnosticModels: containerBetterSymbol.DiagnosticModels
                                               .ToEquatableArray(),
        Type: TypeDeclarationModel.FromSymbol(containerSymbol),
        NeedsRead: needsRead,
        NeedsWrite: needsWrite,
        Members: membersWithSymbols.Select(pair => pair.Member).ToEquatableArray(),
        HasBasePositionScope: hasPositionOrigin,
        Endianness: containerEndianness,
        AlignEnd: alignEnd,
        PadEnd: padEnd,
        EmitDeferred: emitDeferred,
        ContainerProvides: containerProvides,
        InjectedMembers: injectedMembers.ToEquatableArray(),
        PadEndFillByte: padEndFillByte,
        ContainerExpectations: containerExpectations,
        IsPubliclyAccessible: IsPubliclyAccessible_(containerSymbol),
        IsValueType: containerSymbol.IsValueType,
        IsAbstract: containerSymbol.IsAbstract,
        IsGeneric: containerSymbol.IsGenericType,
        HasBaseBinarySchema: containerSymbol.BaseType is { } baseType &&
                             (baseType.HasAttribute<BinarySchemaAttribute>() ||
                              baseType.Implements<IBinary>()),
        HasBaseCustomOrIneligibleSchema: hasBaseCustomOrIneligibleSchema,
        BaseHidesSpanRead: baseHidesSpanRead,
        BaseHidesSpanWrite: baseHidesSpanWrite,
        HasTrackMemberScopesAttribute:
            containerBetterSymbol.Symbol.HasAttribute<TrackMemberScopesAttribute>(),
        ChildOfParentTypeName: parentSymbol?.ToDisplayString(
            SymbolDisplayFormat.MinimallyQualifiedFormat),
        Chunks: chunks,
        Transform: containerTransform,
        AssertMethods: containerAssertMethods,
        ReadNewModel: readNewModel,
        FixedSize: fixedSize,
        SwitchTagMember: switchTagMember,
        HasGenerateStructOfArraysAttribute: hasGenerateStructOfArraysAttr,
        IsStructOfArraysTarget: hasGenerateStructOfArraysAttr,
        DiConstructor: containerDiCtor);

    FixedSizeAndSkipToPositionValidator.ValidateContainer(
        containerBetterSymbol,
        container);
    StructOfArraysValidator.ValidateContainer(
        containerBetterSymbol,
        container,
        membersWithSymbols);

    return container with {
        DiagnosticModels =
            containerBetterSymbol.DiagnosticModels.ToEquatableArray()
    };
  }

  private static void EvaluateBaseSpanInheritance_(
      INamedTypeSymbol containerSymbol,
      BetterSymbolCache symbolCache,
      IBinarySchemaContainerParser parser,
      out bool hasBaseCustomOrIneligibleSchema,
      out bool baseHidesSpanRead,
      out bool baseHidesSpanWrite) {
    hasBaseCustomOrIneligibleSchema = false;
    baseHidesSpanRead = false;
    baseHidesSpanWrite = false;

    for (var b = containerSymbol.BaseType;
         b != null && b.SpecialType is SpecialType.None;
         b = b.BaseType) {
      if (b.OriginalDefinition.Equals(
              containerSymbol.OriginalDefinition,
              SymbolEqualityComparer.Default)) {
        hasBaseCustomOrIneligibleSchema = true;
        return;
      }

      var hasBinaryAttr = b.HasAttribute<BinarySchemaAttribute>();
      if (b.MemberNames.Any(m => m is "Read" or "Write") ||
          (!hasBinaryAttr && b.Implements<IBinary>())) {
        hasBaseCustomOrIneligibleSchema = true;
        foreach (var iface in b.AllInterfaces) {
          if (iface.Name == "ISchemaSpanFastMutableReadable") {
            baseHidesSpanRead = true;
          } else if (iface.Name == "ISchemaSpanFastWritable") {
            baseHidesSpanWrite = true;
          }
        }
        return;
      }

      if (!hasBinaryAttr) {
        continue;
      }

      if (b.Locations.All(l => !l.IsInSource)) {
        if (!SpanFastPathClassifier.IsNestedSymbolEligible(
                b,
                default,
                forRead: true,
                allowAbstract: true) ||
            !SpanFastPathClassifier.IsNestedSymbolEligible(
                b,
                default,
                forRead: false,
                allowAbstract: true)) {
          hasBaseCustomOrIneligibleSchema = true;
        }
        if (!b.IsAbstract) {
          foreach (var iface in b.AllInterfaces) {
            if (iface.Name == "ISchemaSpanFastMutableReadable") {
              baseHidesSpanRead = true;
            } else if (iface.Name == "ISchemaSpanFastWritable") {
              baseHidesSpanWrite = true;
            }
          }
        }
        continue;
      }

      var baseContainer = symbolCache.GetOrParseContainer(b, parser);
      var baseSteps = baseContainer.ToBinarySteps();
      var baseFixups =
          ConstantFixupResolver.ComputeConstantFixups(baseContainer, baseSteps);
      SpanFastPathClassifier.EvaluateContainer(
          baseContainer,
          baseSteps,
          baseFixups,
          out var baseCanRead,
          out var baseCanWrite,
          ignoreAbstract: true);
      if ((baseContainer.NeedsRead && !baseCanRead) ||
          (baseContainer.NeedsWrite && !baseCanWrite)) {
        hasBaseCustomOrIneligibleSchema = true;
      } else if (!baseContainer.IsAbstract) {
        if (baseCanRead &&
            baseContainer.ReadNewModel is not { UsesReadNewConstruction: true }) {
          baseHidesSpanRead = true;
        }
        if (baseCanWrite) {
          baseHidesSpanWrite = true;
        }
      }
    }
  }

  private static void MarkSelfRelativeCapturePositions_(
      List<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)> membersWithSymbols) {
    var selfRelativeOffsetMemberNames =
        new HashSet<string>(System.StringComparer.Ordinal);
    foreach (var (member, _, _, _) in membersWithSymbols) {
      if (member is ISchemaValueMember {
              Offset: {
                  SelfRelative: true,
                  OffsetMemberName: { } selfOffsetName
              }
          } &&
          !selfOffsetName.Contains('.')) {
        selfRelativeOffsetMemberNames.Add(selfOffsetName);
      }
    }

    if (selfRelativeOffsetMemberNames.Count == 0) {
      return;
    }

    for (var i = 0; i < membersWithSymbols.Count; ++i) {
      var entry = membersWithSymbols[i];
      if (entry.Member is SchemaValueMember valueMember &&
          selfRelativeOffsetMemberNames.Contains(valueMember.Name)) {
        membersWithSymbols[i] = (
            valueMember with { CaptureReadPosition = true },
            entry.BetterSymbol,
            entry.TypeInfo,
            entry.BoundAttributes);
      }
    }
  }

  private static void ValidateContainerAndMembers_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      List<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)> membersWithSymbols) {
    foreach (var validator in ValidatorManager.AllContainerValidators) {
      validator.Validate(containerBetterSymbol);
    }

    foreach (var (member, memberSymbol, memberTypeInfo, boundAttributes) in membersWithSymbols) {
      if (memberSymbol.HasAttribute<IgnoreAttribute>() ||
          memberSymbol.HasAttribute<SwitchTagAttribute>()) {
        continue;
      }

      switch (member) {
        case ISchemaValueMember valueMember: {
          var validatorBoundAttributes =
              boundAttributes ??
              new BoundMemberAttributes(containerBetterSymbol, memberSymbol);
          foreach (var validator in ValidatorManager.AllValueMemberValidators) {
            validator.Validate(
                memberSymbol,
                memberTypeInfo,
                valueMember,
                validatorBoundAttributes);
          }
          break;
        }
        case ISchemaMethodMember methodMember: {
          foreach (var validator in ValidatorManager.AllMethodMemberValidators) {
            validator.Validate(memberSymbol, methodMember);
          }
          break;
        }
      }
    }
  }

  private static void GetReadWriteNeeds_(
      INamedTypeSymbol containerSymbol,
      out bool needsRead,
      out bool needsWrite) {
    needsRead = ReadNewParser.AnalyzePreMemberParse(containerSymbol).NeedsRead;
    GetWriteNeeds_(containerSymbol, out needsWrite);
  }

  private static void GetWriteNeeds_(
      INamedTypeSymbol containerSymbol,
      out bool needsWrite) {
    needsWrite = containerSymbol.Implements<IBinarySerializable>() &&
                 containerSymbol.MemberNames.All(member => member != "Write");
  }

  private static EquatableArray<FixedExpectationModel> ParseExpectations_(
      IBetterSymbol symbol,
      Endianness? staticEndianness) {
    var list = new List<FixedExpectationModel>();
    foreach (var attr in symbol.GetAttributes<System.Attribute>()) {
      switch (attr) {
        case MagicAttribute magic:
          list.Add(new FixedExpectationModel(
              Kind: FixedExpectationKind.MAGIC_STRING,
              MagicValue: magic.Value,
              MagicEncoding: magic.Encoding,
              MagicNullTerminated: magic.NullTerminated,
              StaticEndianness: staticEndianness,
              MagicReverseBytes: magic.ReverseBytes));
          break;
        case AssertBytesAttribute assertBytes:
          list.Add(new FixedExpectationModel(
              Kind: FixedExpectationKind.BYTES,
              ExpectedBytes: assertBytes.ExpectedBytes.ToEquatableArray()));
          break;
      }
    }
    return list.ToEquatableArray();
  }

  private static EquatableArray<EmitDeferredModel> ParseEmitAtEndDeferredModels_(
      ISymbol containerSymbol) {
    var list = new List<EmitDeferredModel>();
    foreach (var attrData in containerSymbol.GetAttributeData<WEmitDeferredAtEndAttribute>()) {
      if (SchemaKeyParser.TryParseEmitDeferredAttribute(attrData, out var key, out var align)) {
        list.Add(new EmitDeferredModel(key, align));
      }
    }
    return list.ToEquatableArray();
  }

  private static EquatableArray<EmitDeferredModel> ParseEmitAtDeferredModels_(
      ISymbol memberSymbol) {
    var list = new List<EmitDeferredModel>();
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var attrData in memberSymbol.GetAttributeData<WEmitDeferredAtAttribute>()) {
      if (SchemaKeyParser.TryParseEmitDeferredAttribute(attrData, out var key, out var align) &&
          seen.Add(key.CanonicalKey)) {
        list.Add(new EmitDeferredModel(key, align));
      }
    }
    return list.ToEquatableArray();
  }

  private static EquatableArray<SchemaKeyModel> ParseMarkLabelKeys_(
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

  private static EquatableArray<ProvideModel> ParseProvideModels_(ISymbol symbol) {
    var list = new List<ProvideModel>();
    foreach (var (exportedType, key, error) in ProvideValidator.GetProvideEntries_(symbol)) {
      if (error != KeyParseError.NONE) {
        continue;
      }

      list.Add(new ProvideModel(
          exportedType?.WithNullableAnnotation(NullableAnnotation.None)
                      .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
          key));
    }
    return list.ToEquatableArray();
  }

  private static bool CanTypeSymbolBeNull_(ITypeSymbol typeSymbol)
    => typeSymbol.IsReferenceType ||
       typeSymbol.NullableAnnotation == NullableAnnotation.Annotated ||
       typeSymbol is INamedTypeSymbol {
           OriginalDefinition.SpecialType: SpecialType.System_Nullable_T
       };

  private static InjectMemberModel ParseInjectMember_(
      INamedTypeSymbol containerSymbol,
      ISymbol memberSymbol,
      ITypeSymbol memberTypeSymbol,
      ReadNewParser.PreAnalysis? preReadNew = null,
      IParameterSymbol? primaryCtorParam = null) {
    var isReadOnly = memberSymbol switch {
        IFieldSymbol field => field.IsReadOnly,
        IPropertySymbol prop => prop.SetMethod is null or { IsInitOnly: true },
        _ => true,
    };

    var inCtor = preReadNew?.CtorCandidateMemberNames.Contains(memberSymbol.Name) == true ||
                 primaryCtorParam != null;
    var canAssignInReadNew = !isReadOnly ||
                             inCtor ||
                             (preReadNew?.TreatInitOnlyAsWritable == true &&
                              memberSymbol is IPropertySymbol { SetMethod.IsInitOnly: true });

    var effectiveType = primaryCtorParam?.Type ?? memberTypeSymbol;
    var isNullable = false;
    var unwrapped = effectiveType.WithNullableAnnotation(NullableAnnotation.None);
    if (effectiveType is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValue) {
      unwrapped = nullableValue.TypeArguments[0];
      isNullable = true;
    } else if (effectiveType.NullableAnnotation == NullableAnnotation.Annotated) {
      isNullable = true;
    }

    var qualifiedTypeName =
        unwrapped is INamedTypeSymbol namedTarget
            ? containerSymbol.GetQualifiedNameFromCurrentSymbol(namedTarget)
            : unwrapped.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    var injectKey = SchemaKeyModel.None;
    var attrSource = memberSymbol.HasAttribute<InjectFromContextAttribute>()
        ? memberSymbol.GetAttributeData<InjectFromContextAttribute>()
        : primaryCtorParam?.GetAttributeData<InjectFromContextAttribute>() ??
          Enumerable.Empty<AttributeData>();
    foreach (var attrData in attrSource) {
      SchemaKeyParser.TryParseInjectAttribute(attrData, out var parsedKey, out var parseError);
      if (parseError == KeyParseError.NONE) {
        injectKey = parsedKey;
      }
      break;
    }

    return new InjectMemberModel(
        Name: memberSymbol.Name,
        QualifiedTypeName: qualifiedTypeName,
        IsNullable: isNullable,
        IsReadOnly: isReadOnly,
        IsValueType: memberTypeSymbol.IsValueType,
        CanAssignInReadNew: canAssignInReadNew,
        Key: injectKey);
  }

  private static ISchemaValueMember? ParseNonSkippedField_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      BoundMemberAttributes boundAttributes,
      (TypeInfoParser.ParseStatus, ISymbol, ITypeSymbol, ITypeInfo?)
          parsedMember,
      EquatableArray<ProvideModel> memberProvides,
      bool provideRequiresNullCheck,
      Endianness? staticContainerEndianness,
      bool containerNeedsWrite,
      bool usesReadNewConstruction) {
    var (parseStatus, memberSymbol, _, memberTypeInfo) = parsedMember;

    if (parseStatus == TypeInfoParser.ParseStatus.NOT_IMPLEMENTED) {
      memberBetterSymbol.ReportDiagnostic(Rules.NotSupported);
      return null;
    }

    var hasSwitchOn = memberBetterSymbol.HasAttribute<SwitchOnAttribute>();
    var converterMember = ExtensionFeatureParsers.TryParseConverter(
        memberBetterSymbol,
        memberTypeInfo!,
        containerTypeSymbol);
    var hasConverter = converterMember != null;
    var hasChunk =
        memberBetterSymbol.HasAttribute<ChunkCaseAttribute>() ||
        memberBetterSymbol.HasAttribute<ChunkDefaultAttribute>();
    if (!hasConverter &&
        !hasChunk &&
        !ContainerMemberParser.ValidateConvertibilityIfContainer(
            containerTypeSymbol,
            memberBetterSymbol,
            memberTypeInfo,
            hasSwitchOn)) {
      return null;
    }

    IMemberType memberType;
    if (converterMember != null) {
      memberType = converterMember;
    } else if (hasSwitchOn &&
        UnionParser.TryParseUnionMember(
            memberBetterSymbol,
            containerBetterSymbol,
            memberTypeInfo!,
            memberTypeInfo!.IsReadOnly,
            memberTypeInfo.IsNullable,
            out var unionMemberType) &&
        unionMemberType != null) {
      memberType = unionMemberType;
    } else {
      memberType = MemberReferenceUtil.WrapTypeInfoWithMemberType(
          memberTypeInfo!,
          containerTypeSymbol,
          containerBetterSymbol.SymbolCache);
    }

    if (converterMember == null) {
      memberType = PrimitiveMemberParser.ParseOuterAttributes(
          memberBetterSymbol,
          memberTypeInfo!,
          memberType,
          boundAttributes);
      memberType = ExtensionFeatureParsers.ParseChecksum(
          memberBetterSymbol,
          containerBetterSymbol,
          memberTypeInfo!,
          memberType);
    }

    var decorators = MemberDecoratorParser.Parse(
        containerBetterSymbol,
        memberBetterSymbol,
        memberTypeInfo!,
        boundAttributes,
        containerNeedsWrite,
        usesReadNewConstruction);

    if (converterMember == null) {
      var (targetMemberType, targetTypeInfo) =
          memberType is SequenceMemberType sequenceMember &&
          memberTypeInfo is ISequenceTypeInfo seqTypeInfo
              ? (sequenceMember.ElementType, seqTypeInfo.ElementTypeInfo)
              : (memberType, memberTypeInfo!);

      targetMemberType = PrimitiveMemberParser.ApplyElementFormats(
          memberBetterSymbol,
          targetTypeInfo,
          targetMemberType,
          containerBetterSymbol);
      targetMemberType = ContainerMemberParser.ApplyChildRelation(
          containerTypeSymbol,
          memberBetterSymbol,
          targetTypeInfo,
          targetMemberType);

      memberType = memberType is SequenceMemberType outerSequence
          ? outerSequence with { ElementType = targetMemberType }
          : targetMemberType;

      memberType = PrimitiveMemberParser.ParsePostFormatAttributes(
          memberBetterSymbol,
          memberTypeInfo!,
          memberType,
          boundAttributes);

      memberType = StringMemberParser.ParseString(
          memberBetterSymbol,
          memberType,
          boundAttributes);
      memberType = SequenceMemberParser.ParseSequence(
          containerBetterSymbol,
          containerTypeSymbol,
          memberBetterSymbol,
          memberTypeInfo!,
          memberType,
          boundAttributes,
          decorators.Offset,
          usesReadNewConstruction);

      new SupportedElementTypeAsserter()
          .AssertElementTypesAreSupported(memberBetterSymbol,
                                          containerTypeSymbol,
                                          memberTypeInfo!,
                                          memberType,
                                          isChunkMember: hasChunk);
    }

    if (decorators.Offset is OffsetModel {
            IndexChain: not null,
            StrideBytes: 0,
            IsInvalidIndexTarget: false,
            HasIndexOnSequenceOffset: false,
            HasStrideWithoutIndex: false,
        } uninferredOffset) {
      var inferredStride = 0u;
      var unableToInfer = false;
      if (decorators.AlignStart != null ||
          decorators.AlignEnd != null ||
          decorators.ScopedSize != null) {
        unableToInfer = true;
      } else if (decorators.FixedSize is { } fs) {
        if (!fs.IsDynamic &&
            fs.AlignEnd == 0 &&
            fs.ConstSizeBytes is > 0 and var constSize) {
          inferredStride = (decorators.PadStart ?? 0) + constSize;
        } else {
          unableToInfer = true;
        }
      } else if (SizeUtil.TryGetSizeOfType(memberType, out var staticMemberSize) &&
                 staticMemberSize > 0) {
        inferredStride =
            checked((uint) staticMemberSize) +
            (decorators.PadStart ?? 0) +
            (decorators.PadEnd ?? 0);
        if (inferredStride == 0) {
          unableToInfer = true;
        }
      } else {
        unableToInfer = true;
      }

      decorators = decorators with {
          Offset = uninferredOffset with {
              StrideBytes = inferredStride,
              IsUnableToInferStride = unableToInfer,
          }
      };
    }

    var memberTransform = ExtensionFeatureParsers.ParseTransform(
        memberBetterSymbol,
        containerTypeSymbol,
        memberBetterSymbol.Name,
        usesReadNewConstruction: usesReadNewConstruction);
    var validateRange = ExtensionFeatureParsers.ParseValidateRange(
        memberBetterSymbol,
        memberType);
    var assertMethods = ExtensionFeatureParsers.ParseAssertMethods(
        memberBetterSymbol,
        containerTypeSymbol,
        memberTypeInfo!.TypeSymbol);

    var staticMemberEndianness =
        decorators.Endianness is { Kind: EndiannessBindingKind.STATIC } me
            ? me.StaticEndianness
            : decorators.Endianness == null
                ? staticContainerEndianness
                : (Endianness?) null;
    var memberExpectations = ParseExpectations_(
        memberBetterSymbol,
        staticMemberEndianness);
    var memberEmitDeferred = ParseEmitAtDeferredModels_(memberSymbol);

    return new SchemaValueMember(
        Name: memberSymbol.Name,
        MemberType: memberType,
        IsSkipped: false,
        AlignStart: decorators.AlignStart,
        AlignEnd: decorators.AlignEnd,
        PadStart: decorators.PadStart,
        PadEnd: decorators.PadEnd,
        If: decorators.If,
        Offset: decorators.Offset,
        ScopedSize: decorators.ScopedSize,
        DeferredKey: decorators.DeferredKey,
        MarkLabels: decorators.MarkLabels,
        IsPosition: decorators.IsPosition,
        CaptureReadPosition: false,
        IsShared: decorators.IsShared,
        Endianness: decorators.Endianness,
        Provides: memberProvides,
        ProvideRequiresNullCheck: provideRequiresNullCheck,
        PadStartFillByte: decorators.PadStartFillByte,
        PadEndFillByte: decorators.PadEndFillByte,
        Expectations: memberExpectations,
        EmitDeferredBefore: memberEmitDeferred,
        IsNotEof: decorators.IsNotEof,
        MinRemainingBytes: decorators.MinRemainingBytes,
        IsChunkMember: decorators.IsChunkMember,
        Transform: memberTransform,
        ValidateRange: validateRange,
        AssertMethods: assertMethods,
        MemberTypeQualifiedName:
            containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                parsedMember.Item3),
        SkipToPosition: decorators.SkipToPosition,
        FixedSize: decorators.FixedSize);
  }

  private static ISchemaMember? ParseSkippedField_(
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      (TypeInfoParser.ParseStatus, ISymbol, ITypeSymbol, ITypeInfo?)
          parsedMember,
      EquatableArray<ProvideModel> memberProvides,
      bool provideRequiresNullCheck,
      Endianness? staticContainerEndianness) {
    var (parseStatus, memberSymbol, _, memberTypeInfo) = parsedMember;
    if (parseStatus == TypeInfoParser.ParseStatus.NOT_IMPLEMENTED) {
      return memberProvides.Count > 0
          ? new SchemaProvideMember(
                memberSymbol.Name,
                memberProvides,
                provideRequiresNullCheck)
          : null;
    }

    var memberType = MemberReferenceUtil.WrapTypeInfoWithMemberType(
        memberTypeInfo!,
        containerTypeSymbol,
        memberBetterSymbol.SymbolCache);

    return new SchemaValueMember(
        Name: memberSymbol.Name,
        MemberType: memberType,
        IsSkipped: true,
        AlignStart: null,
        AlignEnd: null,
        PadStart: null,
        PadEnd: null,
        If: null,
        Offset: null,
        ScopedSize: null,
        DeferredKey: default,
        MarkLabels: default,
        IsPosition: false,
        CaptureReadPosition: false,
        IsShared: false,
        Endianness: null,
        Provides: memberProvides,
        ProvideRequiresNullCheck: provideRequiresNullCheck);
  }
}