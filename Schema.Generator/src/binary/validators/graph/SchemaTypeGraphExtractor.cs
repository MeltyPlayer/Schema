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

  public static ImmutableArray<SectionGraphNode> ExtractFromTypeDeclaration(
      TypeDeclarationSyntax typeSyntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel) {
    if (!IsCanonicalTypeDeclaration_(typeSymbol, typeSyntax) ||
        !IsRelevantType_(typeSymbol)) {
      return ImmutableArray<SectionGraphNode>.Empty;
    }

    var results = ImmutableArray.CreateBuilder<SectionGraphNode>();
    var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    ExtractClosure_(typeSymbol, semanticModel.Compilation, visited, results);
    return results.ToImmutable();
  }

  public static ImmutableArray<SectionGraphNode> ExtractNodesFromCompilation(
      Compilation compilation) {
    var results = ImmutableArray.CreateBuilder<SectionGraphNode>();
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

  private static bool IsCanonicalTypeDeclaration_(
      INamedTypeSymbol symbol,
      TypeDeclarationSyntax syntax) {
    SyntaxReference? fallbackRef = null;
    foreach (var syntaxRef in symbol.DeclaringSyntaxReferences) {
      fallbackRef ??= syntaxRef;
      if (syntaxRef.GetSyntax() is TypeDeclarationSyntax candidate &&
          HasRelevantDeclarationSyntax(candidate)) {
        return syntaxRef.SyntaxTree == syntax.SyntaxTree &&
               syntaxRef.Span == syntax.Span;
      }
    }

    return fallbackRef != null &&
           fallbackRef.SyntaxTree == syntax.SyntaxTree &&
           fallbackRef.Span == syntax.Span;
  }

  private static bool IsRelevantType_(INamedTypeSymbol symbol)
    => HasAttributeByType_(symbol, typeof(BinarySchemaAttribute)) ||
       ImplementsBinarySerializable_(symbol) ||
       ImplementsBinaryDeserializable_(symbol);

  private static bool NeedsOutOfBandExtraction_(INamedTypeSymbol symbol)
    => symbol.DeclaringSyntaxReferences.Length == 0 ||
       (symbol.IsGenericType &&
        !SymbolEqualityComparer.Default.Equals(symbol, symbol.ConstructedFrom));

  private static void ExtractClosure_(
      INamedTypeSymbol rootSymbol,
      Compilation compilation,
      HashSet<INamedTypeSymbol> visited,
      ImmutableArray<SectionGraphNode>.Builder results) {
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
      ImmutableArray<SectionGraphNode>.Builder results) {

    var isGenericDef =
        symbol.IsGenericType &&
        symbol.TypeParameters.Length > 0 &&
        SymbolEqualityComparer.Default.Equals(symbol, symbol.ConstructedFrom);
    var isAbstractOrInterface =
        symbol.TypeKind == TypeKind.Interface || symbol.IsAbstract;
    var hasBinarySchemaAttr =
        HasAttributeByType_(symbol, typeof(BinarySchemaAttribute));
    var isSerializable = ImplementsBinarySerializable_(symbol);
    var needsRead =
        hasBinarySchemaAttr &&
        ImplementsBinaryDeserializable_(symbol) &&
        symbol.MemberNames.All(m => m != "Read");
    var needsWrite =
        hasBinarySchemaAttr &&
        ImplementsBinarySerializable_(symbol) &&
        symbol.MemberNames.All(m => m != "Write");

    var emitSections = new List<string>();
    var usedSections = new List<string>();
    var emitQueueEntries = new List<QueueSectionEntry>();
    var usedQueueEntries = new List<QueueSectionEntry>();
    var containerProvidedKeys = new HashSet<string>(StringComparer.Ordinal);
    var memberProvides = new List<MemberProvideEntry>();
    var requiredInjects = new List<RequiredInjectEntry>();
    var rwEntries = new List<RwRoleEntry>();
    var deferredMembers = new HashSet<string>(StringComparer.Ordinal);
    var hasLocalSpaceBoundary =
        HasAttributeByType_(symbol, typeof(PositionOriginAttribute));

    foreach (var attrData in symbol.GetAttributes()) {
      if (attrData.AttributeClass?.IsType<WEmitDeferredAtEndAttribute>() == true &&
          attrData.ConstructorArguments.Length >= 1 &&
          attrData.ConstructorArguments[0].Value is string name &&
          !string.IsNullOrWhiteSpace(name)) {
        if (!emitSections.Contains(name)) {
          emitSections.Add(name);
        }
        emitQueueEntries.Add(new QueueSectionEntry(name, int.MaxValue));
      }
    }

    foreach (var exportedType in ProvideValidator.GetProvideExportedTypes_(symbol)) {
      CollectExportedKeys_(exportedType ?? symbol, containerProvidedKeys);
    }

    var children = new List<SectionChildRef>();
    var childSet = new HashSet<SectionChildRef>();
    var hasOpenBinarySerializableMember = false;
    var extraTypesToExtract = new List<INamedTypeSymbol>();

    var isChild = IsChildType_(symbol);
    var memberOrdinal = 0;
    foreach (var member in symbol.GetInstanceMembers()) {
      if (member is IMethodSymbol methodSymbol) {
        var methodOrdinal = memberOrdinal++;
        var isReadOrWrite =
            IsReadOrReadLogicMethod_(methodSymbol) ||
            IsWriteOrWriteLogicMethod_(methodSymbol);
        if (HasAttributeByType_(methodSymbol, typeof(WLogicAttribute))) {
          foreach (var attrData in methodSymbol.GetAttributes()) {
            if (attrData.AttributeClass?.IsType<WEmitDeferredAtAttribute>() == true &&
                attrData.ConstructorArguments.Length >= 1 &&
                attrData.ConstructorArguments[0].Value is string qName &&
                !string.IsNullOrWhiteSpace(qName)) {
              if (!emitSections.Contains(qName)) {
                emitSections.Add(qName);
              }
              emitQueueEntries.Add(new QueueSectionEntry(qName, methodOrdinal));
            }
          }
        }
        if (isReadOrWrite) {
          ScanMethodInvocations_(
              methodSymbol,
              methodOrdinal,
              compilation,
              ref hasLocalSpaceBoundary,
              usedSections,
              emitSections,
              usedQueueEntries,
              emitQueueEntries,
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
      foreach (var exportedType in ProvideValidator.GetProvideExportedTypes_(member)) {
        var targetProvideType = exportedType ?? memberType;
        if (targetProvideType != null) {
          CollectExportedKeys_(targetProvideType, memberProvideKeys);
        }
      }

      if (memberProvideKeys.Count > 0) {
        memberProvides.Add(new MemberProvideEntry(
            currentOrdinal,
            memberProvideKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray()));
      }

      if (HasAttributeByType_(member, typeof(InjectIntoContextAttribute))) {
        if (memberType != null &&
            !IsInjectOptionalNullable_(memberType, out var unwrappedInjectType)) {
          requiredInjects.Add(new RequiredInjectEntry(
              GetTypeKey_(unwrappedInjectType),
              member.Name,
              unwrappedInjectType.Name));
        }
        continue;
      }

      if (HasAttributeByType_(member, typeof(IgnoreAttribute))) {
        continue;
      }

      if (isChild &&
          member.Name == nameof(IChildOf<IBinaryConvertible>.Parent)) {
        continue;
      }

      var memberUnionCases = new List<ITypeSymbol>();
      foreach (var attrData in member.GetAttributes()) {
        if (attrData.AttributeClass?.IsType<WDeferWithinAttribute>() == true) {
          deferredMembers.Add(member.Name);
          if (attrData.ConstructorArguments.Length >= 1 &&
              attrData.ConstructorArguments[0].Value is string secName &&
              !string.IsNullOrWhiteSpace(secName)) {
            if (!usedSections.Contains(secName)) {
              usedSections.Add(secName);
            }
            usedQueueEntries.Add(new QueueSectionEntry(secName, currentOrdinal));
          }
        } else if (attrData.AttributeClass?.IsType<WEmitDeferredAtAttribute>() == true) {
          if (attrData.ConstructorArguments.Length >= 1 &&
              attrData.ConstructorArguments[0].Value is string emitName &&
              !string.IsNullOrWhiteSpace(emitName)) {
            if (!emitSections.Contains(emitName)) {
              emitSections.Add(emitName);
            }
            emitQueueEntries.Add(new QueueSectionEntry(emitName, currentOrdinal));
          }
        } else if (attrData.AttributeClass?.IsType<WPointerToAttribute>() == true ||
                   attrData.AttributeClass?.IsType<WPointerToOrNullAttribute>() == true ||
                   attrData.AttributeClass?.IsType<PointersToElementsAttribute>() == true ||
                   attrData.AttributeClass?.IsType<PointersToElementsOrNullAttribute>() == true) {
          foreach (var namedArg in attrData.NamedArguments) {
            if (namedArg.Key == nameof(IWPointerToAttribute.BaseQueue) &&
                namedArg.Value.Value is string baseSecName &&
                !string.IsNullOrWhiteSpace(baseSecName)) {
              if (!usedSections.Contains(baseSecName)) {
                usedSections.Add(baseSecName);
              }
              usedQueueEntries.Add(new QueueSectionEntry(baseSecName, currentOrdinal));
            }
          }
        } else if (attrData.AttributeClass?.IsType<SwitchCaseAttribute>() == true &&
                   attrData.ConstructorArguments.Length == 2 &&
                   attrData.ConstructorArguments[1].Value is ITypeSymbol unionTarget) {
          memberUnionCases.Add(unionTarget);
        } else if (attrData.AttributeClass?.IsType<SwitchDefaultAttribute>() == true &&
                   attrData.ConstructorArguments.Length == 1 &&
                   attrData.ConstructorArguments[0].Value is ITypeSymbol defaultTarget) {
          memberUnionCases.Add(defaultTarget);
        }

        if (hasBinarySchemaAttr && !isAbstractOrInterface && !isGenericDef) {
          CollectRwRoleEntry_(symbol, member, attrData, rwEntries);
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
      CollectExportedKeys_(symbol, domainBaseKeys, includeSelf: false);
    }

    results.Add(new SectionGraphNode {
        TypeKey = GetTypeKey_(symbol),
        DisplayName = symbol.Name,
        Location = LocationModel.FromLocation(symbol.Locations.FirstOrDefault()),
        IsGenericDefinition = isGenericDef,
        IsAbstractOrInterface = isAbstractOrInterface,
        HasBinarySchemaAttribute = hasBinarySchemaAttr,
        IsSerializable = isSerializable,
        NeedsRead = needsRead,
        NeedsWrite = needsWrite,
        HasLocalSpaceBoundary = hasLocalSpaceBoundary,
        HasOpenBinarySerializableMember = hasOpenBinarySerializableMember,
        EmitSections = emitSections.ToEquatableArray(),
        UsedSections = usedSections.ToEquatableArray(),
        EmitQueueEntries = emitQueueEntries.ToEquatableArray(),
        UsedQueueEntries = usedQueueEntries.ToEquatableArray(),
        ContainerProvidedKeys =
            containerProvidedKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray(),
        MemberProvides = memberProvides.ToEquatableArray(),
        RequiredInjects = requiredInjects.ToEquatableArray(),
        DirectChildren = children.ToEquatableArray(),
        DomainBaseAndInterfaceKeys =
            domainBaseKeys.Distinct(StringComparer.Ordinal).ToEquatableArray(),
        RwEntries = rwEntries.ToEquatableArray(),
        DeferredMembers = deferredMembers.OrderBy(m => m, StringComparer.Ordinal).ToEquatableArray(),
    });

    return extraTypesToExtract;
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

  private static void CollectExportedKeys_(
      ITypeSymbol typeSymbol,
      ICollection<string> target,
      bool includeSelf = true) {
    var unwrapped = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    if (unwrapped is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValue) {
      unwrapped = nullableValue.TypeArguments[0];
    }

    if (includeSelf && !IsMarkerInterfaceOrObjectSymbol_(unwrapped)) {
      target.Add(GetTypeKey_(unwrapped));
    }

    foreach (var iface in unwrapped.AllInterfaces) {
      if (!IsMarkerInterfaceOrObject_(iface)) {
        target.Add(GetTypeKey_(iface));
      }
    }

    var baseType = unwrapped.BaseType;
    while (baseType != null && !IsMarkerInterfaceOrObject_(baseType)) {
      target.Add(GetTypeKey_(baseType));
      baseType = baseType.BaseType;
    }
  }

  private static void CollectTypeReferences_(
      ITypeSymbol typeSymbol,
      bool isUnionCaseExplicit,
      int memberOrdinal,
      HashSet<SectionChildRef> childSet,
      List<SectionChildRef> children,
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
      if (ImplementsBinarySerializable_(unwrapped)) {
        hasOpenBinarySerializableMember = true;
      }
    } else if (IsRelevantType_(unwrapped)) {
      var isOpenGeneric =
          unwrapped.IsGenericType &&
          unwrapped.TypeArguments.Any(a => a.TypeKind == TypeKind.TypeParameter);
      if (!isOpenGeneric) {
        var childRef = new SectionChildRef(
            GetTypeKey_(unwrapped),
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

  private static void ScanMethodInvocations_(
      IMethodSymbol methodSymbol,
      int methodOrdinal,
      Compilation compilation,
      ref bool hasLocalSpaceBoundary,
      List<string> usedSections,
      List<string> emitSections,
      List<QueueSectionEntry> usedQueueEntries,
      List<QueueSectionEntry> emitQueueEntries,
      HashSet<string> containerProvidedKeys,
      List<RequiredInjectEntry> requiredInjects) {
    foreach (var syntaxRef in methodSymbol.DeclaringSyntaxReferences) {
      var syntax = syntaxRef.GetSyntax();
      if (!compilation.SyntaxTrees.Contains(syntax.SyntaxTree)) {
        continue;
      }

      var semanticModel = compilation.GetSemanticModel(syntax.SyntaxTree);
      foreach (var invocation in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
        var invokedMethod = semanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        if (invokedMethod == null ||
            !IsReaderWriterOrProvidedType_(invokedMethod.ContainingType)) {
          continue;
        }

        switch (invokedMethod.Name) {
          case nameof(IPositionScopeStack.PushPositionScope): {
            hasLocalSpaceBoundary = true;
            break;
          }
          case nameof(IBinaryWriter.DeferToQueue): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName)) {
              if (!usedSections.Contains(secName)) {
                usedSections.Add(secName);
              }
              usedQueueEntries.Add(new QueueSectionEntry(secName, methodOrdinal));
            }
            break;
          }
          case nameof(IBinaryWriter.PopAndEmitQueueScope): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName)) {
              if (!emitSections.Contains(secName)) {
                emitSections.Add(secName);
              }
              emitQueueEntries.Add(new QueueSectionEntry(secName, int.MaxValue));
            }
            break;
          }
          case nameof(IProvidedStack.PushProvided): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 1) {
              ITypeSymbol? provideType = null;
              if (args.Count >= 2 &&
                  args[1].Expression is TypeOfExpressionSyntax typeOfExpr) {
                provideType = semanticModel.GetTypeInfo(typeOfExpr.Type).Type;
              }
              provideType ??= semanticModel.GetTypeInfo(args[0].Expression).Type;
              if (provideType != null) {
                CollectExportedKeys_(provideType, containerProvidedKeys);
              }
            }
            break;
          }
          case nameof(IProvidedStack.GetProvided): {
            if (invokedMethod.TypeArguments.Length == 1) {
              var reqType = invokedMethod.TypeArguments[0].WithNullableAnnotation(
                  NullableAnnotation.None);
              requiredInjects.Add(new RequiredInjectEntry(
                  GetTypeKey_(reqType),
                  methodSymbol.Name,
                  reqType.Name,
                  AllowSelfProvide: true,
                  MemberOrdinal: methodOrdinal));
            }
            break;
          }
        }
      }
    }
  }

  private static bool IsReadOrReadLogicMethod_(IMethodSymbol methodSymbol) {
    if (HasAttributeByType_(methodSymbol, typeof(RLogicAttribute))) {
      return true;
    }

    return methodSymbol.Name == nameof(IBinaryDeserializable.Read) &&
           methodSymbol.Parameters.Length == 1 &&
           methodSymbol.Parameters[0].Type.IsType<IBinaryReader>();
  }

  private static bool IsWriteOrWriteLogicMethod_(IMethodSymbol methodSymbol) {
    if (HasAttributeByType_(methodSymbol, typeof(WLogicAttribute))) {
      return true;
    }

    return methodSymbol.Name == nameof(IBinarySerializable.Write) &&
           methodSymbol.Parameters.Length == 1 &&
           methodSymbol.Parameters[0].Type.IsType<IBinaryWriter>();
  }

  private static bool IsReaderWriterOrProvidedType_(INamedTypeSymbol? type)
    => type != null &&
       (type.IsType<IBinaryReader>() ||
        type.IsType<IBinaryWriter>() ||
        type.IsType<ITopLevelBinaryWriter>() ||
        type.IsType<IPositionScopeStack>() ||
        type.IsType<IProvidedStack>() ||
        type.Name is "SchemaBinaryReader" or "SchemaBinaryWriter");

  private static bool ImplementsBinarySerializable_(ITypeSymbol symbol)
    => symbol.IsType<IBinarySerializable>() ||
       symbol.AllInterfaces.Any(i => i.IsType<IBinarySerializable>());

  private static bool ImplementsBinaryDeserializable_(ITypeSymbol symbol)
    => symbol.IsType<IBinaryDeserializable>() ||
       symbol.AllInterfaces.Any(i => i.IsType<IBinaryDeserializable>());

  private static bool IsChildType_(ITypeSymbol symbol)
    => symbol.AllInterfaces.Any(
        i => i.IsGenericType && i.OriginalDefinition.IsType(typeof(IChildOf<>)));

  private static bool IsMarkerInterfaceOrObjectSymbol_(ITypeSymbol symbol)
    => symbol is INamedTypeSymbol named && IsMarkerInterfaceOrObject_(named);

  private static bool IsMarkerInterfaceOrObject_(INamedTypeSymbol symbol)
    => symbol.SpecialType == SpecialType.System_Object ||
       symbol.IsType<IBinary>() ||
       symbol.IsType<IBinarySerializable>() ||
       symbol.IsType<IBinaryDeserializable>() ||
       symbol.IsType<IBinaryConvertible>() ||
       symbol.SpecialType == SpecialType.System_ValueType;

  private static bool HasAttributeByType_(ISymbol symbol, Type attributeType) {
    var fullName = attributeType.FullName;
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() == fullName ||
          attr.AttributeClass?.IsType(attributeType) == true) {
        return true;
      }
    }

    return false;
  }

  private static void CollectRwRoleEntry_(
      INamedTypeSymbol containerSymbol,
      ISymbol memberSymbol,
      AttributeData attrData,
      List<RwRoleEntry> target) {
    var attrClass = attrData.AttributeClass;
    if (attrClass == null) {
      return;
    }

    RwRoleKind? role = null;
    string attrDisplayName;
    if (attrClass.IsType<RElementCountAttribute>()) {
      role = RwRoleKind.R_SEQUENCE_LENGTH;
      attrDisplayName = "RElementCount";
    } else if (attrClass.IsType<WElementCountOfAttribute>()) {
      role = RwRoleKind.W_LENGTH_OF_SEQUENCE;
      attrDisplayName = "WElementCountOf";
    } else if (attrClass.IsType<RByteLengthAttribute>()) {
      role = RwRoleKind.R_BYTE_LENGTH;
      attrDisplayName = "RByteLength";
    } else if (attrClass.IsType<WByteLengthOfAttribute>()) {
      role = RwRoleKind.W_BYTE_LENGTH_OF;
      attrDisplayName = "WByteLengthOf";
    } else if (attrClass.IsType<RCharCountAttribute>()) {
      role = RwRoleKind.R_STRING_LENGTH;
      attrDisplayName = "RCharCount";
    } else if (attrClass.IsType<WCharCountOfAttribute>()) {
      role = RwRoleKind.W_LENGTH_OF_STRING;
      attrDisplayName = "WCharCountOf";
    } else if (attrClass.IsType<RAtPointerAttribute>()) {
      role = RwRoleKind.R_AT_POSITION;
      attrDisplayName = "RAtPointer";
    } else if (attrClass.IsType<WPointerToAttribute>()) {
      role = RwRoleKind.W_POINTER_TO;
      attrDisplayName = "WPointerTo";
    } else if (attrClass.IsType<RAtPointerOrNullAttribute>()) {
      role = RwRoleKind.R_AT_POSITION_OR_NULL;
      attrDisplayName = "RAtPointerOrNull";
    } else if (attrClass.IsType<WPointerToOrNullAttribute>()) {
      role = RwRoleKind.W_POINTER_TO_OR_NULL;
      attrDisplayName = "WPointerToOrNull";
    } else if (attrClass.IsType<RScopedSizeAttribute>()) {
      role = RwRoleKind.R_SCOPED_SIZE;
      attrDisplayName = "RScopedSize";
    } else if (attrClass.IsType<WSizeOfMemberAttribute>()) {
      role = RwRoleKind.W_SIZE_OF_MEMBER;
      attrDisplayName = "WSizeOfMember";
    } else if (attrClass.IsType<RPointersToElementsAttribute>()) {
      role = RwRoleKind.R_POINTERS_TO_ELEMENTS;
      attrDisplayName = "RPointersToElements";
    } else if (attrClass.IsType<RPointersToElementsOrNullAttribute>()) {
      role = RwRoleKind.R_POINTERS_TO_ELEMENTS_OR_NULL;
      attrDisplayName = "RPointersToElementsOrNull";
    } else if (attrClass.IsType<RIfAttribute>()) {
      role = RwRoleKind.R_IF;
      attrDisplayName = "RIf";
    } else if (attrClass.IsType<WHasValueAttribute>()) {
      role = RwRoleKind.W_HAS_VALUE;
      attrDisplayName = "WHasValue";
    } else {
      return;
    }

    var memberLoc = LocationModel.FromLocation(
        attrData.ApplicationSyntaxReference?.GetSyntax().GetLocation() ??
        memberSymbol.Locations.FirstOrDefault());

    if (role is RwRoleKind.R_POINTERS_TO_ELEMENTS
            or RwRoleKind.R_POINTERS_TO_ELEMENTS_OR_NULL) {
      target.Add(new RwRoleEntry {
          MemberName = memberSymbol.Name,
          Role = role.Value,
          AttributeDisplayName = attrDisplayName,
          IsTargetResolved = false,
          IsViaInject = false,
          IsTargetReadOnlyOrIgnored = false,
          TargetTypeKey = "",
          TargetMemberName = "",
          Location = memberLoc,
      });
      return;
    }

    var targetPath = GetFirstStringMemberPathArg_(containerSymbol, attrData);
    if (string.IsNullOrWhiteSpace(targetPath)) {
      return;
    }

    ResolveMemberPathForRw_(
        containerSymbol,
        targetPath!,
        out var resolved,
        out var isViaInject,
        out var isTargetReadOnlyOrIgnored,
        out var targetTypeKey,
        out var targetMemberName);

    target.Add(new RwRoleEntry {
        MemberName = memberSymbol.Name,
        Role = role.Value,
        AttributeDisplayName = attrDisplayName,
        IsTargetResolved = resolved,
        IsViaInject = isViaInject,
        IsTargetReadOnlyOrIgnored = isTargetReadOnlyOrIgnored,
        TargetTypeKey = targetTypeKey,
        TargetMemberName = targetMemberName,
        Location = memberLoc,
    });
  }

  private static string? GetFirstStringMemberPathArg_(
      INamedTypeSymbol containerSymbol,
      AttributeData attrData) {
    if (attrData.ConstructorArguments.Length == 0 ||
        attrData.ConstructorArguments[0].Value is not string rawString) {
      return null;
    }

    if (attrData.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax attrSyntax &&
        attrSyntax.ArgumentList?.Arguments is { Count: > 0 } argList) {
      var firstParamName = attrData.AttributeConstructor?.Parameters.FirstOrDefault()?.Name;
      var matchingArg =
          (firstParamName != null
              ? argList.FirstOrDefault(a => a.NameColon?.Name.Identifier.ValueText == firstParamName)
              : null) ??
          argList.FirstOrDefault(a => a.NameColon == null && a.NameEquals == null);
      if (matchingArg?.Expression is InvocationExpressionSyntax {
              Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }
          } invocation) {
        return NameofUtil.GetChainedAccessFromCallerArgumentExpression(
            containerSymbol,
            invocation.ToString());
      }
    }

    return rawString;
  }

  private static void ResolveMemberPathForRw_(
      INamedTypeSymbol containerSymbol,
      string path,
      out bool resolved,
      out bool isViaInject,
      out bool isTargetReadOnlyOrIgnored,
      out string targetTypeKey,
      out string targetMemberName) {
    resolved = false;
    isViaInject = false;
    isTargetReadOnlyOrIgnored = false;
    targetTypeKey = "";
    targetMemberName = "";

    var currentType = containerSymbol;
    var segments = path.Split('.');
    for (var i = 0; i < segments.Length; ++i) {
      var seg = segments[i];
      ISymbol? foundMember = null;
      foreach (var m in currentType.GetInstanceMembers()) {
        if (m is (IFieldSymbol or IPropertySymbol) && m.Name == seg) {
          foundMember = m;
        }
      }

      if (foundMember == null) {
        return;
      }

      if (HasAttributeByType_(foundMember, typeof(InjectIntoContextAttribute))) {
        resolved = true;
        isViaInject = true;
        return;
      }

      var memberType = foundMember switch {
          IFieldSymbol f => f.Type,
          IPropertySymbol p => p.Type,
          _ => null,
      };
      if (memberType == null) {
        return;
      }

      if (i == segments.Length - 1) {
        resolved = true;
        var hasSetter = foundMember switch {
            IFieldSymbol f => !f.IsReadOnly,
            IPropertySymbol p => p.SetMethod is { IsInitOnly: false },
            _ => false,
        };
        var isMutableInPlace =
            !hasSetter && IsMutableInPlaceReferenceType_(memberType);
        isTargetReadOnlyOrIgnored =
            HasAttributeByType_(foundMember, typeof(IgnoreAttribute)) ||
            (!hasSetter && !isMutableInPlace);
        targetTypeKey = GetTypeKey_(currentType);
        targetMemberName = foundMember.Name;
        return;
      }

      var unwrapped = memberType.WithNullableAnnotation(NullableAnnotation.None);
      if (unwrapped is not INamedTypeSymbol nextNamed) {
        return;
      }

      currentType = nextNamed;
    }
  }

  private static bool IsMutableInPlaceReferenceType_(ITypeSymbol typeSymbol) {
    var unwrapped = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    if (unwrapped.SpecialType == SpecialType.System_String ||
        unwrapped is IArrayTypeSymbol ||
        unwrapped.IsValueType) {
      return false;
    }

    if (unwrapped is INamedTypeSymbol named) {
      if (named.IsSequence(out _, out var sequenceType)) {
        return !sequenceType.IsConstLength();
      }

      if (named.OriginalDefinition.ToDisplayString() ==
          "System.Collections.Generic.IReadOnlyCollection<T>") {
        return false;
      }

      if (named.TypeKind is TypeKind.Class or TypeKind.Interface) {
        return true;
      }
    }

    return false;
  }

  private static bool IsCollectionLikeNamedType_(INamedTypeSymbol unwrapped)
    => unwrapped.IsSequence(out _, out _) ||
       unwrapped.AllInterfaces.Any(
           i => i.IsGenericType &&
                i.OriginalDefinition.SpecialType ==
                SpecialType.System_Collections_Generic_IEnumerable_T);

  private static string GetTypeKey_(ITypeSymbol symbol)
    => symbol.WithNullableAnnotation(NullableAnnotation.None)
             .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
