using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.util;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.validators;

internal static class SchemaTypeGraphExtractor {
  public static bool HasRelevantDeclarationSyntax(TypeDeclarationSyntax tds)
    => tds.AttributeLists.Count > 0 ||
       tds.BaseList != null ||
       HasMemberAttributes_(tds);

  private static bool HasMemberAttributes_(TypeDeclarationSyntax tds) {
    foreach (var member in tds.Members) {
      if (member.AttributeLists.Count > 0) {
        return true;
      }
    }

    return false;
  }

  public static ImmutableArray<SchemaTypeGraphNode> ExtractFromTypeDeclaration(
      TypeDeclarationSyntax typeSyntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel) {
    if (!AttributeDeclarationUtil.IsCanonicalTypeDeclaration(
            typeSymbol,
            typeSyntax,
            HasRelevantDeclarationSyntax) ||
        !IsRelevantType_(typeSymbol)) {
      return ImmutableArray<SchemaTypeGraphNode>.Empty;
    }

    var results = ImmutableArray.CreateBuilder<SchemaTypeGraphNode>();
    var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    ExtractClosure_(typeSymbol, semanticModel.Compilation, visited, results);
    return results.ToImmutable();
  }

  public static ImmutableArray<SchemaTypeGraphNode> ExtractNodesFromCompilation(
      Compilation compilation) {
    var results = ImmutableArray.CreateBuilder<SchemaTypeGraphNode>();
    var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    var seenDeclared = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

    foreach (var tree in compilation.SyntaxTrees) {
      var semanticModel = compilation.GetSemanticModel(tree);
      foreach (var typeDecl in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()) {
        if (semanticModel.GetDeclaredSymbol(typeDecl) is not INamedTypeSymbol symbol ||
            !seenDeclared.Add(symbol) ||
            !IsRelevantType_(symbol)) {
          continue;
        }

        ExtractClosure_(symbol, compilation, visited, results);
      }
    }

    return results.ToImmutable();
  }

  private static bool IsRelevantType_(INamedTypeSymbol symbol)
    => symbol.HasAttribute(typeof(BinarySchemaAttribute)) ||
       symbol.IsBinarySerializable() ||
       symbol.IsBinaryDeserializable();

  private static bool NeedsOutOfBandExtraction_(INamedTypeSymbol symbol)
    => symbol.DeclaringSyntaxReferences.Length == 0 ||
       (symbol.IsGenericType &&
        !SymbolEqualityComparer.Default.Equals(symbol, symbol.ConstructedFrom));

  private static void ExtractClosure_(
      INamedTypeSymbol rootSymbol,
      Compilation compilation,
      HashSet<INamedTypeSymbol> visited,
      ImmutableArray<SchemaTypeGraphNode>.Builder results) {
    var pending = new Queue<(INamedTypeSymbol Symbol, bool IsRoot)>();
    pending.Enqueue((rootSymbol, true));

    while (pending.Count > 0) {
      var (symbol, isRoot) = pending.Dequeue();
      if (!isRoot && !NeedsOutOfBandExtraction_(symbol)) {
        continue;
      }

      if (!visited.Add(symbol)) {
        continue;
      }

      var extraTypes = ExtractSingleNode_(symbol, compilation, results);
      foreach (var extra in extraTypes) {
        if (NeedsOutOfBandExtraction_(extra) && !visited.Contains(extra)) {
          pending.Enqueue((extra, false));
        }
      }
    }
  }

  private static List<INamedTypeSymbol> ExtractSingleNode_(
      INamedTypeSymbol symbol,
      Compilation compilation,
      ImmutableArray<SchemaTypeGraphNode>.Builder results) {

    var isGenericDef =
        symbol.IsGenericType &&
        symbol.TypeParameters.Length > 0 &&
        SymbolEqualityComparer.Default.Equals(symbol, symbol.ConstructedFrom);
    var isAbstractOrInterface =
        symbol.TypeKind == TypeKind.Interface || symbol.IsAbstract;
    var hasBinarySchemaAttr =
        symbol.HasAttribute(typeof(BinarySchemaAttribute));
    var isSerializable = symbol.IsBinarySerializable();
    var needsRead =
        hasBinarySchemaAttr &&
        symbol.IsBinaryDeserializable() &&
        symbol.MemberNames.All(m => m != "Read" && m != "ReadNew");
    var needsWrite =
        hasBinarySchemaAttr &&
        symbol.IsBinarySerializable() &&
        symbol.MemberNames.All(m => m != "Write");

    var emitDeferred = new List<SchemaKeyModel>();
    var usedDeferred = new List<SchemaKeyModel>();
    var emitDeferredEntries = new List<DeferredSectionEntry>();
    var usedDeferredEntries = new List<DeferredSectionEntry>();
    var markedLabels = new List<MarkedLabelEntry>();
    var labelPointers = new List<LabelPointerEntry>();
    var containerProvidedKeys = new HashSet<string>(StringComparer.Ordinal);
    var memberProvides = new List<MemberProvideEntry>();
    var requiredInjects = new List<RequiredInjectEntry>();
    var rwEntries = new List<RwRoleEntry>();
    var deferredMembers = new HashSet<string>(StringComparer.Ordinal);
    var sizeOfBasePositionScopeEntries = new List<SizeOfBasePositionScopeEntry>();
    var hasPositionOriginBoundary =
        symbol.HasAttribute(typeof(BasePositionScopeAttribute));

    static void AddUniqueKey_(List<SchemaKeyModel> list, SchemaKeyModel key) {
      var canonical = key.CanonicalKey;
      foreach (var existing in list) {
        if (existing.CanonicalKey == canonical) {
          return;
        }
      }
      list.Add(key);
    }

    foreach (var attrData in symbol.GetAttributes()) {
      if (attrData.AttributeClass?.IsType<WEmitDeferredAtEndAttribute>() == true &&
          SchemaKeyParser.TryParseDeferredAttribute(attrData, out var key)) {
        AddUniqueKey_(emitDeferred, key);
        emitDeferredEntries.Add(new DeferredSectionEntry(key, int.MaxValue));
      } else if (attrData.AttributeClass?.IsAttribute<StreamTransformAttribute>() == true &&
                 WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(attrData, out var containerTxRaw) &&
                 containerTxRaw?.AsNonNullable() is INamedTypeSymbol containerTxNamed) {
        AddDiConstructorRequiredInjects_(
            containerTxNamed,
            symbol,
            $"{symbol.Name} ([{nameof(StreamTransformAttribute)}<{containerTxNamed.Name}>])",
            allowSelfProvide: false,
            memberOrdinal: 0,
            requiredInjects);
      }
    }

    var primaryCtorInjectedParams =
        DiConstructorParser.GetPrimaryCtorInjectedParams(symbol);
    var containerDiCtors = DiConstructorParser.GetCandidateConstructors(symbol)
        .Where(c => c.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>()))
        .ToArray();
    if (containerDiCtors.Length == 1) {
      foreach (var param in containerDiCtors[0].Parameters) {
        if (param.HasAttribute<InjectFromContextAttribute>()) {
          AddParamRequiredInject_(param, symbol, param.Name, allowSelfProvide: false, memberOrdinal: 0, requiredInjects);
        }
      }
    }

    foreach (var (exportedType, provideKey, error) in ProvideValidator.GetProvideEntries_(symbol)) {
      if (error == KeyParseError.NONE) {
        CollectExportedKeys(exportedType ?? symbol, containerProvidedKeys, key: provideKey);
      }
    }

    var children = new List<SchemaChildRef>();
    var childSet = new HashSet<SchemaChildRef>();
    var hasOpenBinarySerializableMember = false;
    var extraTypesToExtract = new List<INamedTypeSymbol>();
    var scopeTrackedTypeKeys = new HashSet<string>(StringComparer.Ordinal);

    var isChild = IsChildType_(symbol);
    var memberOrdinal = 0;
    foreach (var member in symbol.GetInstanceMembers()) {
      if (member is IMethodSymbol methodSymbol) {
        var methodOrdinal = memberOrdinal++;
        var isReadOrWrite =
            IsReadOrReadLogicMethod_(methodSymbol) ||
            IsWriteOrWriteLogicMethod_(methodSymbol);
        if (methodSymbol.HasAttribute(typeof(WLogicAttribute))) {
          foreach (var attrData in methodSymbol.GetAttributes()) {
            if (attrData.AttributeClass?.IsType<WEmitDeferredAtAttribute>() == true &&
                SchemaKeyParser.TryParseDeferredAttribute(attrData, out var dKey)) {
              AddUniqueKey_(emitDeferred, dKey);
              emitDeferredEntries.Add(new DeferredSectionEntry(dKey, methodOrdinal));
            } else if (attrData.AttributeClass?.IsType<WMarkLabelAttribute>() == true &&
                       SchemaKeyParser.TryParseMarkLabelAttribute(attrData, out var lKey)) {
              var attrLoc = LocationModel.FromLocation(
                  attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
                  methodSymbol.Locations.FirstOrDefault());
              markedLabels.Add(new MarkedLabelEntry(
                  lKey,
                  methodSymbol.Name,
                  isConditional: false,
                  methodOrdinal,
                  attrLoc));
            }
          }
        }
        if (isReadOrWrite) {
          MethodInvocationScanner.ScanMethodInvocations(
              methodSymbol,
              methodOrdinal,
              compilation,
              ref hasPositionOriginBoundary,
              usedDeferred,
              emitDeferred,
              usedDeferredEntries,
              emitDeferredEntries,
              markedLabels,
              labelPointers,
              containerProvidedKeys,
              requiredInjects);
        }
        continue;
      }

      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }
      if (member is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      var currentOrdinal = memberOrdinal++;
      var memberType = member switch {
          IFieldSymbol field => field.Type,
          IPropertySymbol prop => prop.Type,
          _ => null,
      };

      var memberProvideKeys = new HashSet<string>(StringComparer.Ordinal);
      foreach (var (exportedType, provideKey, error) in ProvideValidator.GetProvideEntries_(member)) {
        if (error != KeyParseError.NONE) {
          continue;
        }
        var targetProvideType = exportedType ?? memberType;
        if (targetProvideType != null) {
          CollectExportedKeys(targetProvideType, memberProvideKeys, key: provideKey);
        }
      }

      if (memberProvideKeys.Count > 0) {
        memberProvides.Add(new MemberProvideEntry(
            currentOrdinal,
            memberProvideKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray()));
      }

      if (member.HasAttribute<InjectFromContextAttribute>() ||
          (member is IPropertySymbol { SetMethod.IsInitOnly: true } &&
           primaryCtorInjectedParams.ContainsKey(member.Name))) {
        var isAlreadyTrackedViaCtorParam =
            primaryCtorInjectedParams.ContainsKey(member.Name) &&
            containerDiCtors.Length == 1;
        if (!isAlreadyTrackedViaCtorParam) {
          var injectKey = SchemaKeyModel.None;
          var hasValidInjectKey = true;
          foreach (var injectAttrData in member.GetAttributeData<InjectFromContextAttribute>()) {
            SchemaKeyParser.TryParseInjectAttribute(
                injectAttrData,
                out var parsedInjectKey,
                out var injectErr);
            if (injectErr == KeyParseError.NONE) {
              injectKey = parsedInjectKey;
            } else {
              hasValidInjectKey = false;
            }
            break;
          }

          if (hasValidInjectKey &&
              memberType != null &&
              !IsInjectOptionalNullable_(memberType, out var unwrappedInjectType)) {
            var reqTypeKey = SchemaKeyParser.FormatPartitionedProvideKey(
                unwrappedInjectType.GetFullyQualifiedKey(),
                injectKey);
            var displayType = injectKey.IsEmpty
                ? unwrappedInjectType.Name
                : $"{unwrappedInjectType.Name} [Key={injectKey.FormatForDisplay()}]";
            requiredInjects.Add(new RequiredInjectEntry(
                reqTypeKey,
                member.Name,
                displayType));
          }
        }
        continue;
      }

      if (member.HasAttribute(typeof(IgnoreAttribute))) {
        continue;
      }

      if (isChild &&
          member.Name == nameof(IChildOf<IBinaryConvertible>.Parent)) {
        continue;
      }

      var memberUnionCases = new List<ITypeSymbol>();
      var memberIsConditionalMark =
          member.HasAttribute(typeof(IfAttribute)) ||
          member.HasAttribute(typeof(RIfAttribute)) ||
          member.HasAttribute(typeof(RIfNotAttribute)) ||
          member.HasAttribute(typeof(RIfFlagAttribute)) ||
          member.HasAttribute(typeof(RIfNotFlagAttribute)) ||
          member.HasAttribute(typeof(RIfNotEofAttribute)) ||
          member.HasAttribute(typeof(RIfRemainingBytesAtLeastAttribute)) ||
          (memberType != null && IsInjectOptionalNullable_(memberType, out _));
      foreach (var attrData in member.GetAttributes()) {
        var attrCls = attrData.AttributeClass;
        if (attrCls == null) {
          continue;
        }

        if (attrCls.IsType<WDeferToAttribute>()) {
          deferredMembers.Add(member.Name);
          if (SchemaKeyParser.TryParseDeferredAttribute(attrData, out var secKey)) {
            AddUniqueKey_(usedDeferred, secKey);
            usedDeferredEntries.Add(new DeferredSectionEntry(secKey, currentOrdinal, RequiresEmitAfter: true));
          }
        } else if (attrCls.IsType<WEmitDeferredAtAttribute>()) {
          if (SchemaKeyParser.TryParseDeferredAttribute(attrData, out var emitKey)) {
            AddUniqueKey_(emitDeferred, emitKey);
            emitDeferredEntries.Add(new DeferredSectionEntry(emitKey, currentOrdinal));
          }
        } else if (attrCls.IsType<WMarkLabelAttribute>()) {
          if (SchemaKeyParser.TryParseMarkLabelAttribute(attrData, out var labelKey)) {
            var attrLoc = LocationModel.FromLocation(
                attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
                member.Locations.FirstOrDefault());
            markedLabels.Add(new MarkedLabelEntry(
                labelKey,
                member.Name,
                memberIsConditionalMark,
                currentOrdinal,
                attrLoc));
          }
        } else if (attrCls.IsAttribute<WPointerToAttribute>() ||
                   attrCls.IsAttribute<WPointerToOrNullAttribute>() ||
                   attrCls.IsAttribute<WPointerToLabelAttribute>() ||
                   attrCls.IsAttribute<WPointerToLabelOrNullAttribute>() ||
                   attrCls.IsAttribute<WPointerToDeferredAttribute>() ||
                   attrCls.IsAttribute<WPointerToDeferredOrNullAttribute>() ||
                   attrCls.IsAttribute<PointersToElementsAttribute>() ||
                   attrCls.IsAttribute<PointersToElementsOrNullAttribute>()) {
          var attrLoc = LocationModel.FromLocation(
              attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
              member.Locations.FirstOrDefault());

          if ((attrCls.IsAttribute<WPointerToDeferredAttribute>() ||
               attrCls.IsAttribute<WPointerToDeferredOrNullAttribute>()) &&
              SchemaKeyParser.TryParseKeyedPointerAttribute(attrData, out var targetDeferredKey)) {
            AddUniqueKey_(usedDeferred, targetDeferredKey);
            usedDeferredEntries.Add(new DeferredSectionEntry(targetDeferredKey, currentOrdinal, RequiresEmitAfter: false));
          }

          if ((attrCls.IsAttribute<WPointerToLabelAttribute>() ||
               attrCls.IsAttribute<WPointerToLabelOrNullAttribute>()) &&
              SchemaKeyParser.TryParseKeyedPointerAttribute(attrData, out var targetLabelKey)) {
            labelPointers.Add(new LabelPointerEntry(
                targetLabelKey,
                member.Name,
                isNullable: attrCls.IsAttribute<WPointerToLabelOrNullAttribute>(),
                isBaseLabel: false,
                currentOrdinal,
                attrLoc));
          }

          SchemaKeyParser.TryParseBaseDeferredNamedArg(
              attrData,
              out var hasBaseDeferred,
              out var baseDeferredKey,
              out var isInvalidBaseDeferred);
          if (hasBaseDeferred && !isInvalidBaseDeferred) {
            AddUniqueKey_(usedDeferred, baseDeferredKey);
            usedDeferredEntries.Add(new DeferredSectionEntry(baseDeferredKey, currentOrdinal, RequiresEmitAfter: false));
          }

          SchemaKeyParser.TryParseBaseLabelNamedArg(
              attrData,
              out var hasBaseLabel,
              out var baseLabelKey,
              out var isInvalidBaseLabel);
          if (hasBaseLabel && !isInvalidBaseLabel) {
            labelPointers.Add(new LabelPointerEntry(
                baseLabelKey,
                member.Name,
                isNullable: false,
                isBaseLabel: true,
                currentOrdinal,
                attrLoc));
          }
        } else if (attrCls.IsAttribute<StreamTransformAttribute>() ||
                   attrCls.IsAttribute<BinaryConverterAttribute>()) {
          if (WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(attrData, out var helperRaw) &&
              helperRaw?.AsNonNullable() is INamedTypeSymbol helperNamed) {
            AddDiConstructorRequiredInjects_(
                helperNamed,
                symbol,
                $"{member.Name} ({helperNamed.Name})",
                allowSelfProvide: true,
                memberOrdinal: currentOrdinal,
                requiredInjects);
          }
        } else if (attrCls.IsType<WSizeOfBasePositionScopeAttribute>()) {
          var attrLoc = LocationModel.FromLocation(
              attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
              member.Locations.FirstOrDefault());
          sizeOfBasePositionScopeEntries.Add(
              new SizeOfBasePositionScopeEntry(member.Name, attrLoc));
        } else if (attrData.AttributeClass?.IsType<SwitchCaseAttribute>() == true &&
                   attrData.ConstructorArguments.Length == 2) {
          var targetConst =
              attrData.AttributeConstructor?.Parameters is { Length: 2 } ctorParams &&
              ctorParams[1].IsParams
                  ? attrData.ConstructorArguments[0]
                  : attrData.ConstructorArguments[1];
          if (targetConst.Kind == TypedConstantKind.Type &&
              targetConst.Value is ITypeSymbol unionTarget) {
            memberUnionCases.Add(unionTarget);
          }
        } else if (attrData.AttributeClass?.IsType<SwitchCaseRangeAttribute>() == true &&
                   attrData.ConstructorArguments.Length == 3 &&
                   attrData.ConstructorArguments[2].Kind == TypedConstantKind.Type &&
                   attrData.ConstructorArguments[2].Value is ITypeSymbol rangeTarget) {
          memberUnionCases.Add(rangeTarget);
        } else if (attrData.AttributeClass?.IsType<SwitchDefaultAttribute>() == true &&
                   attrData.ConstructorArguments.Length == 1 &&
                   attrData.ConstructorArguments[0].Kind == TypedConstantKind.Type &&
                   attrData.ConstructorArguments[0].Value is ITypeSymbol defaultTarget) {
          memberUnionCases.Add(defaultTarget);
        }

        if (hasBinarySchemaAttr && !isAbstractOrInterface && !isGenericDef) {
          if (attrData.AttributeClass?.IsType<StructOfArraysAttribute>() == true &&
              memberType != null) {
            CollectSoaTargetKeys_(memberType, scopeTrackedTypeKeys);
          }

          CollectRwRoleEntry_(
              symbol,
              member,
              attrData,
              rwEntries,
              scopeTrackedTypeKeys);
        }
      }

      if (memberUnionCases.Count > 0) {
        foreach (var caseType in memberUnionCases) {
          CollectTypeReferences_(
              caseType,
              isUnionCaseExplicit: true,
              currentOrdinal,
              childSet,
              children,
              ref hasOpenBinarySerializableMember,
              extraTypesToExtract);
        }
      } else if (memberType != null) {
        CollectTypeReferences_(
            memberType,
            isUnionCaseExplicit: false,
            currentOrdinal,
            childSet,
            children,
            ref hasOpenBinarySerializableMember,
            extraTypesToExtract);
      }
    }

    var domainBaseKeys = new List<string>();
    if (!isAbstractOrInterface && !isGenericDef) {
      CollectExportedKeys(symbol, domainBaseKeys, includeSelf: false);
    }

    results.Add(new SchemaTypeGraphNode {
        TypeKey = symbol.GetFullyQualifiedKey(),
        DisplayName = symbol.Name,
        Location = LocationModel.FromLocation(symbol.Locations.FirstOrDefault()),
        IsGenericDefinition = isGenericDef,
        IsAbstractOrInterface = isAbstractOrInterface,
        HasBinarySchemaAttribute = hasBinarySchemaAttr,
        IsSerializable = isSerializable,
        NeedsRead = needsRead,
        NeedsWrite = needsWrite,
        HasPositionOriginBoundary = hasPositionOriginBoundary,
        HasOpenBinarySerializableMember = hasOpenBinarySerializableMember,
        EmitDeferred = emitDeferred.ToEquatableArray(),
        UsedDeferred = usedDeferred.ToEquatableArray(),
        EmitDeferredEntries = emitDeferredEntries.ToEquatableArray(),
        UsedDeferredEntries = usedDeferredEntries.ToEquatableArray(),
        MarkedLabels = markedLabels.ToEquatableArray(),
        LabelPointers = labelPointers.ToEquatableArray(),
        ContainerProvidedKeys =
            containerProvidedKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray(),
        MemberProvides = memberProvides.ToEquatableArray(),
        RequiredInjects = requiredInjects.ToEquatableArray(),
        DirectChildren = children.ToEquatableArray(),
        DomainBaseAndInterfaceKeys =
            domainBaseKeys.Distinct(StringComparer.Ordinal).ToEquatableArray(),
        RwEntries = rwEntries.ToEquatableArray(),
        DeferredMembers = deferredMembers.OrderBy(m => m, StringComparer.Ordinal).ToEquatableArray(),
        ScopeTrackedTypeKeys = scopeTrackedTypeKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray(),
        SizeOfBasePositionScopeEntries = sizeOfBasePositionScopeEntries.ToEquatableArray(),
    });

    return extraTypesToExtract;
  }

  private static void AddDiConstructorRequiredInjects_(
      INamedTypeSymbol helperType,
      INamedTypeSymbol referencingContainer,
      string contextName,
      bool allowSelfProvide,
      int memberOrdinal,
      List<RequiredInjectEntry> requiredInjects) {
    var ctors = DiConstructorParser.GetCandidateConstructors(helperType)
        .Where(c => c.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>()))
        .ToArray();
    if (ctors.Length != 1 ||
        ctors[0].Parameters.Any(p => !p.HasAttribute<InjectFromContextAttribute>())) {
      return;
    }

    foreach (var param in ctors[0].Parameters) {
      AddParamRequiredInject_(
          param,
          referencingContainer,
          $"{contextName}.{param.Name}",
          allowSelfProvide,
          memberOrdinal,
          requiredInjects);
    }
  }

  private static void AddParamRequiredInject_(
      IParameterSymbol param,
      INamedTypeSymbol referencingContainer,
      string entryName,
      bool allowSelfProvide,
      int memberOrdinal,
      List<RequiredInjectEntry> requiredInjects) {
    if (ProvideValidator.IsMarkerType(param.Type)) {
      return;
    }

    var injectKey = SchemaKeyModel.None;
    foreach (var attrData in param.GetAttributeData<InjectFromContextAttribute>()) {
      SchemaKeyParser.TryParseInjectAttribute(attrData, out var parsedKey, out var err);
      if (err != KeyParseError.NONE) {
        return;
      }
      injectKey = parsedKey;
      break;
    }

    if (!IsInjectOptionalNullable_(param.Type, out var unwrappedInjectType)) {
      var reqTypeKey = SchemaKeyParser.FormatPartitionedProvideKey(
          unwrappedInjectType.GetFullyQualifiedKey(),
          injectKey);
      var displayType = injectKey.IsEmpty
          ? unwrappedInjectType.Name
          : $"{unwrappedInjectType.Name} [Key={injectKey.FormatForDisplay()}]";
      requiredInjects.Add(new RequiredInjectEntry(
          reqTypeKey,
          entryName,
          displayType,
          AllowSelfProvide: allowSelfProvide,
          MemberOrdinal: memberOrdinal));
    }
  }

  private static bool IsInjectOptionalNullable_(
      ITypeSymbol typeSymbol,
      out ITypeSymbol unwrappedType) {
    if (typeSymbol is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValue) {
      unwrappedType = nullableValue.TypeArguments[0];
      return true;
    }

    if (typeSymbol.NullableAnnotation == NullableAnnotation.Annotated) {
      unwrappedType = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
      return true;
    }

    unwrappedType = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    return false;
  }

  public static void CollectExportedKeys(
      ITypeSymbol typeSymbol,
      ICollection<string> target,
      bool includeSelf = true,
      SchemaKeyModel key = default) {
    var unwrapped = typeSymbol.UnwrapNullable();

    if (includeSelf && !IsMarkerInterfaceOrObjectSymbol_(unwrapped)) {
      target.Add(SchemaKeyParser.FormatPartitionedProvideKey(
          unwrapped.GetFullyQualifiedKey(),
          key));
    }

    foreach (var iface in unwrapped.AllInterfaces) {
      if (!IsMarkerInterfaceOrObject_(iface)) {
        target.Add(SchemaKeyParser.FormatPartitionedProvideKey(
            iface.GetFullyQualifiedKey(),
            key));
      }
    }

    foreach (var baseType in unwrapped.GetBaseTypes()) {
      if (IsMarkerInterfaceOrObject_(baseType)) {
        break;
      }
      target.Add(SchemaKeyParser.FormatPartitionedProvideKey(
          baseType.GetFullyQualifiedKey(),
          key));
    }
  }

  private static void CollectTypeReferences_(
      ITypeSymbol typeSymbol,
      bool isUnionCaseExplicit,
      int memberOrdinal,
      HashSet<SchemaChildRef> childSet,
      List<SchemaChildRef> children,
      ref bool hasOpenBinarySerializableMember,
      List<INamedTypeSymbol> extraTypesToExtract,
      bool isMultipleOrNullable = false) {
    if (typeSymbol.TypeKind == TypeKind.TypeParameter) {
      return;
    }

    if (typeSymbol is IArrayTypeSymbol arrayType) {
      CollectTypeReferences_(
          arrayType.ElementType,
          isUnionCaseExplicit,
          memberOrdinal,
          childSet,
          children,
          ref hasOpenBinarySerializableMember,
          extraTypesToExtract,
          isMultipleOrNullable: true);
      return;
    }

    if (typeSymbol is not INamedTypeSymbol namedType ||
        namedType.IsUnboundGenericType ||
        namedType.TypeKind == TypeKind.Error) {
      return;
    }

    if (namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
        namedType.TypeArguments.Length == 1) {
      CollectTypeReferences_(
          namedType.TypeArguments[0],
          isUnionCaseExplicit,
          memberOrdinal,
          childSet,
          children,
          ref hasOpenBinarySerializableMember,
          extraTypesToExtract,
          isMultipleOrNullable: true);
      return;
    }

    var unwrapped = (INamedTypeSymbol) namedType.WithNullableAnnotation(
        NullableAnnotation.None);
    var memberIsNullableOrCollection =
        isMultipleOrNullable ||
        isUnionCaseExplicit ||
        namedType.NullableAnnotation == NullableAnnotation.Annotated ||
        IsCollectionLikeNamedType_(unwrapped);

    if (IsMarkerInterfaceOrObject_(unwrapped)) {
      if (unwrapped.IsBinarySerializable()) {
        hasOpenBinarySerializableMember = true;
      }
    } else if (IsRelevantType_(unwrapped)) {
      var isOpenGeneric =
          unwrapped.IsGenericType &&
          unwrapped.TypeArguments.Any(a => a.TypeKind == TypeKind.TypeParameter);
      if (!isOpenGeneric) {
        var childRef = new SchemaChildRef(
            unwrapped.GetFullyQualifiedKey(),
            isUnionCaseExplicit,
            memberOrdinal,
            memberIsNullableOrCollection);
        if (childSet.Add(childRef)) {
          children.Add(childRef);
        }

        if (unwrapped.IsGenericType || unwrapped.DeclaringSyntaxReferences.Length == 0) {
          extraTypesToExtract.Add(unwrapped);
        }
      }
    }

    foreach (var typeArg in unwrapped.TypeArguments) {
      CollectTypeReferences_(
          typeArg,
          isUnionCaseExplicit: false,
          memberOrdinal,
          childSet,
          children,
          ref hasOpenBinarySerializableMember,
          extraTypesToExtract,
          isMultipleOrNullable: memberIsNullableOrCollection);
    }
  }

  private static bool IsReadOrReadLogicMethod_(IMethodSymbol methodSymbol) {
    if (methodSymbol.HasAttribute(typeof(RLogicAttribute))) {
      return true;
    }

    return methodSymbol.Name == nameof(IBinaryDeserializable.Read) &&
           methodSymbol.Parameters.Length == 1 &&
           methodSymbol.Parameters[0].Type.IsType<IBinaryReader>();
  }

  private static bool IsWriteOrWriteLogicMethod_(IMethodSymbol methodSymbol) {
    if (methodSymbol.HasAttribute(typeof(WLogicAttribute))) {
      return true;
    }

    return methodSymbol.Name == nameof(IBinarySerializable.Write) &&
           methodSymbol.Parameters.Length == 1 &&
           methodSymbol.Parameters[0].Type.IsType<IBinaryWriter>();
  }

  private static bool IsChildType_(ITypeSymbol symbol)
    => symbol.Implements(typeof(IChildOf<>), out _);

  private static bool IsMarkerInterfaceOrObjectSymbol_(ITypeSymbol symbol)
    => symbol is INamedTypeSymbol named && IsMarkerInterfaceOrObject_(named);

  private static bool IsMarkerInterfaceOrObject_(INamedTypeSymbol symbol)
    => symbol.SpecialType == SpecialType.System_Object ||
       symbol.IsType<IBinary>() ||
       symbol.IsType<IBinarySerializable>() ||
       symbol.IsType<IBinaryDeserializable>() ||
       symbol.IsType<IBinaryConvertible>() ||
       symbol.SpecialType == SpecialType.System_ValueType;

  private static void CollectRwRoleEntry_(
      INamedTypeSymbol containerSymbol,
      ISymbol memberSymbol,
      AttributeData attrData,
      List<RwRoleEntry> target,
      HashSet<string> scopeTrackedTypeKeys) {
    var attrClass = attrData.AttributeClass;
    if (attrClass == null) {
      return;
    }

    if (attrClass.IsType<WChecksumAttribute>()) {
      var startPath = AttributeUtil.GetStringMemberPathArgument(
          attrData,
          1,
          containerSymbol);
      if (!string.IsNullOrWhiteSpace(startPath)) {
        MemberPathResolver.WalkMemberPathForRw(
            containerSymbol,
            startPath!,
            scopeTrackedTypeKeys);
      }

      var endPath = AttributeUtil.GetNamedStringMemberPathArgument(
          attrData,
          nameof(WChecksumAttribute.EndMember),
          containerSymbol);
      if (!string.IsNullOrWhiteSpace(endPath)) {
        MemberPathResolver.WalkMemberPathForRw(
            containerSymbol,
            endPath!,
            scopeTrackedTypeKeys);
      }
      return;
    }

    if (!SchemaAttributeCatalog.TryGetRwRoleSpec(attrClass, out var spec)) {
      return;
    }

    if (spec.Role is RwRoleKind.R_AT_POSITION or RwRoleKind.R_AT_POSITION_OR_NULL &&
        attrData.NamedArguments.Any(
            n => n.Key is nameof(IAtPointerAttribute.Index)
                       or nameof(IAtPointerAttribute.Stride))) {
      return;
    }

    var memberLoc = LocationModel.FromLocation(
        attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
        memberSymbol.Locations.FirstOrDefault());

    if (spec.SecondaryPathProperty is { } secondaryProp) {
      var basePath = AttributeUtil.GetNamedStringMemberPathArgument(
          attrData,
          secondaryProp,
          containerSymbol);
      if (!string.IsNullOrWhiteSpace(basePath)) {
        MemberPathResolver.WalkMemberPathForRw(
            containerSymbol,
            basePath!,
            scopeTrackedTypeKeys);
      }
    }

    if (!spec.HasTargetPath) {
      target.Add(new RwRoleEntry {
          MemberName = memberSymbol.Name,
          Role = spec.Role,
          AttributeDisplayName = spec.DisplayName,
          IsTargetResolved = false,
          IsViaInject = false,
          IsTargetReadOnlyOrIgnored = false,
          TargetTypeKey = "",
          TargetMemberName = "",
          Location = memberLoc,
      });
      return;
    }

    var targetPath = AttributeUtil.GetStringMemberPathArgument(
        attrData,
        spec.TargetPathArgIndex,
        containerSymbol);
    if (string.IsNullOrWhiteSpace(targetPath)) {
      return;
    }

    var walk = MemberPathResolver.WalkMemberPathForRw(
        containerSymbol,
        targetPath!,
        spec.TrackTargetScopes ? scopeTrackedTypeKeys : null);

    if (spec.Role is RwRoleKind.W_POINTER_TO or RwRoleKind.W_POINTER_TO_OR_NULL &&
        walk.Resolved) {
      var attachedMemberType = memberSymbol switch {
          IFieldSymbol f => f.Type,
          IPropertySymbol p => p.Type,
          _ => null,
      };
      if (attachedMemberType is INamedTypeSymbol attachedNamed &&
          IsCollectionLikeNamedType_(attachedNamed) ||
          attachedMemberType is IArrayTypeSymbol) {
        scopeTrackedTypeKeys.Add($"{walk.TargetTypeKey}#{walk.TargetMemberName}");
      }
    }

    target.Add(new RwRoleEntry {
        MemberName = memberSymbol.Name,
        Role = spec.Role,
        AttributeDisplayName = spec.DisplayName,
        IsTargetResolved = walk.Resolved,
        IsViaInject = walk.IsViaInject,
        IsTargetReadOnlyOrIgnored = walk.IsTargetReadOnlyOrIgnored,
        TargetTypeKey = walk.TargetTypeKey,
        TargetMemberName = walk.TargetMemberName,
        Location = memberLoc,
    });
  }

  private static bool IsCollectionLikeNamedType_(INamedTypeSymbol unwrapped)
    => unwrapped.IsSequence(out _, out _) ||
       unwrapped.AllInterfaces.Any(
           i => i.IsGenericType &&
                i.OriginalDefinition.SpecialType ==
                SpecialType.System_Collections_Generic_IEnumerable_T);

  private static void CollectSoaTargetKeys_(
      ITypeSymbol sequenceMemberType,
      HashSet<string> scopeTrackedTypeKeys) {
    ITypeSymbol? elemType = null;
    if (sequenceMemberType is IArrayTypeSymbol arrType) {
      elemType = arrType.ElementType;
    } else if (sequenceMemberType.IsSequence(out var seqElem, out _)) {
      elemType = seqElem;
    }

    if (elemType == null) {
      return;
    }

    CollectSoaKeysForElementType_(elemType, scopeTrackedTypeKeys);
  }

  private static void CollectSoaKeysForElementType_(
      ITypeSymbol elemType,
      HashSet<string> scopeTrackedTypeKeys) {
    var unwrapped = elemType.WithNullableAnnotation(NullableAnnotation.None);
    if (unwrapped is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableVal) {
      unwrapped = nullableVal.TypeArguments[0];
    }

    if (unwrapped.IsTuple(out var tupleElems)) {
      foreach (var tupleEl in tupleElems) {
        CollectSoaKeysForElementType_(tupleEl.Type, scopeTrackedTypeKeys);
      }
      return;
    }

    if (unwrapped is INamedTypeSymbol elemNamed &&
        elemNamed.HasAttribute(typeof(BinarySchemaAttribute))) {
      scopeTrackedTypeKeys.Add("soa:" + elemNamed.GetFullyQualifiedKey());
      if (elemNamed.IsGenericType) {
        scopeTrackedTypeKeys.Add("soa:" + elemNamed.ConstructedFrom.GetFullyQualifiedKey());
      }
    }
  }
}
