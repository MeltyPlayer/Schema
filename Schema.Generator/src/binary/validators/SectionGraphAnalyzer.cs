using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.validators;

public readonly record struct SectionChildRef(
    string TargetTypeKey,
    bool IsUnionCaseExplicit,
    int MemberOrdinal = 0);

public readonly record struct MemberProvideEntry(
    int MemberOrdinal,
    EquatableArray<string> ExportedKeys);

public readonly record struct RequiredInjectEntry(
    string RequiredTypeKey,
    string MemberName,
    string DisplayTypeName);

public readonly record struct SectionGraphDiagnostic(
    string TargetTypeKey,
    bool TargetHasBinarySchema,
    DiagnosticModel Diagnostic);

public sealed class SectionGraphNode : IEquatable<SectionGraphNode> {
  public required string TypeKey { get; init; }
  public required string DisplayName { get; init; }
  public LocationModel Location { get; init; } = LocationModel.None;
  public bool IsGenericDefinition { get; init; }
  public bool IsAbstractOrInterface { get; init; }
  public bool HasBinarySchemaAttribute { get; init; }
  public bool IsSerializable { get; init; }
  public bool HasLocalSpaceBoundary { get; init; }
  public bool HasOpenBinarySerializableMember { get; init; }
  public EquatableArray<string> EmitSections { get; init; }
  public EquatableArray<string> UsedSections { get; init; }
  public EquatableArray<string> ContainerProvidedKeys { get; init; }
  public EquatableArray<MemberProvideEntry> MemberProvides { get; init; }
  public EquatableArray<RequiredInjectEntry> RequiredInjects { get; init; }
  public EquatableArray<SectionChildRef> DirectChildren { get; init; }
  public EquatableArray<string> DomainBaseAndInterfaceKeys { get; init; }

  public bool Equals(SectionGraphNode? other) {
    if (ReferenceEquals(this, other)) {
      return true;
    }

    if (other is null) {
      return false;
    }

    // Intentionally excludes Location so unrelated line shifts don't invalidate caches.
    return this.TypeKey == other.TypeKey &&
           this.DisplayName == other.DisplayName &&
           this.IsGenericDefinition == other.IsGenericDefinition &&
           this.IsAbstractOrInterface == other.IsAbstractOrInterface &&
           this.HasBinarySchemaAttribute == other.HasBinarySchemaAttribute &&
           this.IsSerializable == other.IsSerializable &&
           this.HasLocalSpaceBoundary == other.HasLocalSpaceBoundary &&
           this.HasOpenBinarySerializableMember == other.HasOpenBinarySerializableMember &&
           this.EmitSections.Equals(other.EmitSections) &&
           this.UsedSections.Equals(other.UsedSections) &&
           this.ContainerProvidedKeys.Equals(other.ContainerProvidedKeys) &&
           this.MemberProvides.Equals(other.MemberProvides) &&
           this.RequiredInjects.Equals(other.RequiredInjects) &&
           this.DirectChildren.Equals(other.DirectChildren) &&
           this.DomainBaseAndInterfaceKeys.Equals(other.DomainBaseAndInterfaceKeys);
  }

  public override bool Equals(object? obj) => this.Equals(obj as SectionGraphNode);

  public override int GetHashCode() {
    unchecked {
      var hash = 17;
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.TypeKey);
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.DisplayName);
      hash = hash * 31 + this.IsGenericDefinition.GetHashCode();
      hash = hash * 31 + this.IsAbstractOrInterface.GetHashCode();
      hash = hash * 31 + this.HasBinarySchemaAttribute.GetHashCode();
      hash = hash * 31 + this.IsSerializable.GetHashCode();
      hash = hash * 31 + this.HasLocalSpaceBoundary.GetHashCode();
      hash = hash * 31 + this.HasOpenBinarySerializableMember.GetHashCode();
      hash = hash * 31 + this.EmitSections.GetHashCode();
      hash = hash * 31 + this.UsedSections.GetHashCode();
      hash = hash * 31 + this.ContainerProvidedKeys.GetHashCode();
      hash = hash * 31 + this.MemberProvides.GetHashCode();
      hash = hash * 31 + this.RequiredInjects.GetHashCode();
      hash = hash * 31 + this.DirectChildren.GetHashCode();
      hash = hash * 31 + this.DomainBaseAndInterfaceKeys.GetHashCode();
      return hash;
    }
  }
}

public static class SectionGraphAnalyzer {
  private readonly record struct ResolvedParentEdge(
      string ParentKey,
      int MemberOrdinal,
      HashSet<string> ProvidedKeys);

  static SectionGraphAnalyzer() {
    // Ensure Rule descriptors on ValidatorManager are initialized.
    _ = ValidatorManager.AllDiagnosticDescriptors;
  }

  public static ImmutableArray<SectionGraphNode> ExtractFromTypeDeclaration(
      TypeDeclarationSyntax typeSyntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel) {
    if (!IsCanonicalTypeDeclaration_(typeSymbol, typeSyntax)) {
      return ImmutableArray<SectionGraphNode>.Empty;
    }

    if (!IsRelevantType_(typeSymbol)) {
      return ImmutableArray<SectionGraphNode>.Empty;
    }

    var results = ImmutableArray.CreateBuilder<SectionGraphNode>();
    var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    ExtractRecursive_(typeSymbol, semanticModel.Compilation, visited, results);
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
            !seenDeclared.Add(symbol)) {
          continue;
        }

        if (!IsRelevantType_(symbol)) {
          continue;
        }

        ExtractRecursive_(symbol, compilation, visited, results);
      }
    }

    return results.ToImmutable();
  }

  public static ImmutableArray<SectionGraphDiagnostic> Validate(
      IReadOnlyList<SectionGraphNode> rawNodes) {
    if (rawNodes.Count == 0) {
      return ImmutableArray<SectionGraphDiagnostic>.Empty;
    }

    var nodesByKey = new Dictionary<string, SectionGraphNode>(StringComparer.Ordinal);
    foreach (var node in rawNodes) {
      if (!nodesByKey.TryGetValue(node.TypeKey, out var existing) ||
          (existing.Location == LocationModel.None &&
           node.Location != LocationModel.None)) {
        nodesByKey[node.TypeKey] = node;
      }
    }

    // Index concrete implementers/subclasses per domain interface/base class.
    var implementersByBaseKey =
        new Dictionary<string, List<string>>(StringComparer.Ordinal);
    foreach (var node in nodesByKey.Values) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition) {
        continue;
      }

      foreach (var baseKey in node.DomainBaseAndInterfaceKeys) {
        if (!implementersByBaseKey.TryGetValue(baseKey, out var list)) {
          list = [];
          implementersByBaseKey[baseKey] = list;
        }

        list.Add(node.TypeKey);
      }
    }

    // Build concrete-only directed graph: parentKey -> childKeys & childKey -> parentEdges.
    var childrenByParent =
        new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
    var parentEdgesByChild =
        new Dictionary<string, List<ResolvedParentEdge>>(StringComparer.Ordinal);

    foreach (var node in nodesByKey.Values) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition) {
        continue;
      }

      var resolvedChildren = new HashSet<string>(StringComparer.Ordinal);
      foreach (var childRef in node.DirectChildren) {
        if (!nodesByKey.TryGetValue(childRef.TargetTypeKey, out var targetNode)) {
          continue;
        }

        var edgeProvidedKeys = BuildEdgeProvidedKeys_(node, childRef.MemberOrdinal);
        void AddResolvedChild(string childKey) {
          resolvedChildren.Add(childKey);
          if (!parentEdgesByChild.TryGetValue(childKey, out var edgeList)) {
            edgeList = [];
            parentEdgesByChild[childKey] = edgeList;
          }

          edgeList.Add(new ResolvedParentEdge(
              node.TypeKey,
              childRef.MemberOrdinal,
              edgeProvidedKeys));
        }

        if (!targetNode.IsAbstractOrInterface && !targetNode.IsGenericDefinition) {
          AddResolvedChild(targetNode.TypeKey);
        } else if (!childRef.IsUnionCaseExplicit &&
                   implementersByBaseKey.TryGetValue(targetNode.TypeKey, out var implKeys)) {
          foreach (var implKey in implKeys) {
            AddResolvedChild(implKey);
          }
        }
      }

      childrenByParent[node.TypeKey] = resolvedChildren;
    }

    var diagnostics = ImmutableArray.CreateBuilder<SectionGraphDiagnostic>();
    var reportedMissingSections = new HashSet<(string TargetKey, string Section)>();
    var reportedMissingProvides =
        new HashSet<(string RootKey, string RequiredTypeKey, string SourceKey, string MemberName)>();

    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition) {
        continue;
      }

      // Upward section validation: stop at local space boundaries or roots.
      if (node.IsSerializable) {
        foreach (var sectionName in node.UsedSections) {
          var failingTargets = FindFailingRootsUpward_(
              node.TypeKey,
              nodesByKey,
              parentEdgesByChild,
              stopAtLocalSpaceBoundary: true,
              isSelfSatisfied: current => current.EmitSections.Contains(sectionName),
              isEdgeSatisfied: _ => false);

          foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
            if (!reportedMissingSections.Add((failingKey, sectionName))) {
              continue;
            }

            var failingNode = nodesByKey[failingKey];
            diagnostics.Add(new SectionGraphDiagnostic(
                TargetTypeKey: failingKey,
                TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
                Diagnostic: DiagnosticModel.Create(
                    SectionValidator.MISSING_EMIT_SECTION_RULE.DiagnosticDescriptor,
                    failingNode.Location.ToLocation(),
                    failingNode.DisplayName,
                    sectionName,
                    node.DisplayName)));
          }
        }
      }

      // Upward [Inject] validation: cross local space boundaries until reaching a parent [Provide]
      // (container-level or prior-sibling member-level) or failing at root / cycle.
      foreach (var injectReq in node.RequiredInjects) {
        var failingTargets = FindFailingRootsUpward_(
            node.TypeKey,
            nodesByKey,
            parentEdgesByChild,
            stopAtLocalSpaceBoundary: false,
            isSelfSatisfied: _ => false,
            isEdgeSatisfied: edge => edge.ProvidedKeys.Contains(injectReq.RequiredTypeKey));

        foreach (var failingKey in failingTargets.OrderBy(k => k, StringComparer.Ordinal)) {
          if (!reportedMissingProvides.Add(
                  (failingKey, injectReq.RequiredTypeKey, node.TypeKey, injectReq.MemberName))) {
            continue;
          }

          var failingNode = nodesByKey[failingKey];
          diagnostics.Add(new SectionGraphDiagnostic(
              TargetTypeKey: failingKey,
              TargetHasBinarySchema: failingNode.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor,
                  failingNode.Location.ToLocation(),
                  failingNode.DisplayName,
                  injectReq.DisplayTypeName,
                  injectReq.MemberName,
                  node.DisplayName)));
        }
      }
    }

    // Downward section validation: every [WEmitQueueAtEnd("X")] must be used by itself or a reachable
    // descendant within the same position scope (not shadowed by an inner WEmitQueueAtEnd("X")).
    foreach (var node in nodesByKey.Values.OrderBy(n => n.TypeKey, StringComparer.Ordinal)) {
      if (node.IsAbstractOrInterface || node.IsGenericDefinition || !node.IsSerializable) {
        continue;
      }

      foreach (var sectionName in node.EmitSections) {
        if (node.UsedSections.Contains(sectionName)) {
          continue;
        }

        var used = false;
        var sawOpenBinarySerializable = node.HasOpenBinarySerializableMember;
        var visited = new HashSet<string>(StringComparer.Ordinal) { node.TypeKey };
        var queue = new Queue<string>();

        if (childrenByParent.TryGetValue(node.TypeKey, out var directChildren)) {
          foreach (var childKey in directChildren) {
            queue.Enqueue(childKey);
          }
        }

        while (queue.Count > 0 && !used) {
          var childKey = queue.Dequeue();
          if (!visited.Add(childKey)) {
            continue;
          }

          var childNode = nodesByKey[childKey];
          // Local space boundaries isolate sections completely.
          if (childNode.HasLocalSpaceBoundary) {
            continue;
          }

          if (childNode.UsedSections.Contains(sectionName)) {
            used = true;
            break;
          }

          // An inner emitter shadows this section for its own subtree.
          if (childNode.EmitSections.Contains(sectionName)) {
            continue;
          }

          if (childNode.HasOpenBinarySerializableMember) {
            sawOpenBinarySerializable = true;
          }

          if (childrenByParent.TryGetValue(childKey, out var grandChildren)) {
            foreach (var grandChildKey in grandChildren) {
              queue.Enqueue(grandChildKey);
            }
          }
        }

        if (!used && !sawOpenBinarySerializable) {
          diagnostics.Add(new SectionGraphDiagnostic(
              TargetTypeKey: node.TypeKey,
              TargetHasBinarySchema: node.HasBinarySchemaAttribute,
              Diagnostic: DiagnosticModel.Create(
                  SectionValidator.EMIT_SECTION_NOT_USED_RULE.DiagnosticDescriptor,
                  node.Location.ToLocation(),
                  node.DisplayName,
                  sectionName)));
        }
      }
    }

    return diagnostics.ToImmutable();
  }

  private static HashSet<string> BuildEdgeProvidedKeys_(
      SectionGraphNode parentNode,
      int childMemberOrdinal) {
    var keys = new HashSet<string>(
        parentNode.ContainerProvidedKeys,
        StringComparer.Ordinal);
    foreach (var memberProvide in parentNode.MemberProvides) {
      if (memberProvide.MemberOrdinal < childMemberOrdinal) {
        foreach (var k in memberProvide.ExportedKeys) {
          keys.Add(k);
        }
      }
    }

    return keys;
  }

  private static HashSet<string> FindFailingRootsUpward_(
      string startKey,
      IReadOnlyDictionary<string, SectionGraphNode> nodesByKey,
      IReadOnlyDictionary<string, List<ResolvedParentEdge>> parentEdgesByChild,
      bool stopAtLocalSpaceBoundary,
      Func<SectionGraphNode, bool> isSelfSatisfied,
      Func<ResolvedParentEdge, bool> isEdgeSatisfied) {
    var failingTargets = new HashSet<string>(StringComparer.Ordinal);
    var activePath = new HashSet<string>(StringComparer.Ordinal) { startKey };
    var checkedParentBranches = new HashSet<(string ChildKey, string ParentKey, int Ordinal)>();

    void WalkUpward(string currentKey) {
      var current = nodesByKey[currentKey];
      if (isSelfSatisfied(current)) {
        return;
      }

      if (stopAtLocalSpaceBoundary && current.HasLocalSpaceBoundary) {
        failingTargets.Add(currentKey);
        return;
      }

      if (!parentEdgesByChild.TryGetValue(currentKey, out var incomingEdges) ||
          incomingEdges.Count == 0) {
        failingTargets.Add(currentKey);
        return;
      }

      foreach (var edge in incomingEdges) {
        if (isEdgeSatisfied(edge)) {
          continue;
        }

        if (activePath.Contains(edge.ParentKey)) {
          // Cycle detected without encountering a satisfier on this cycle path.
          failingTargets.Add(currentKey);
          continue;
        }

        if (!checkedParentBranches.Add((currentKey, edge.ParentKey, edge.MemberOrdinal))) {
          continue;
        }

        activePath.Add(edge.ParentKey);
        WalkUpward(edge.ParentKey);
        activePath.Remove(edge.ParentKey);
      }
    }

    WalkUpward(startKey);
    return failingTargets;
  }

  private static bool IsCanonicalTypeDeclaration_(
      INamedTypeSymbol symbol,
      TypeDeclarationSyntax syntax) {
    foreach (var syntaxRef in symbol.DeclaringSyntaxReferences) {
      if (syntaxRef.SyntaxTree == syntax.SyntaxTree &&
          syntaxRef.Span == syntax.Span) {
        return true;
      }

      // First declaring syntax reference wins.
      return false;
    }

    return false;
  }

  private static bool IsRelevantType_(INamedTypeSymbol symbol)
    => HasAttributeByType_(symbol, typeof(BinarySchemaAttribute)) ||
       ImplementsBinarySerializable_(symbol) ||
       ImplementsBinaryDeserializable_(symbol);

  private static void ExtractRecursive_(
      INamedTypeSymbol symbol,
      Compilation compilation,
      HashSet<INamedTypeSymbol> visited,
      ImmutableArray<SectionGraphNode>.Builder results) {
    if (!visited.Add(symbol)) {
      return;
    }

    var isGenericDef =
        symbol.IsGenericType &&
        symbol.TypeParameters.Length > 0 &&
        SymbolEqualityComparer.Default.Equals(symbol, symbol.ConstructedFrom);
    var isAbstractOrInterface =
        symbol.TypeKind == TypeKind.Interface || symbol.IsAbstract;
    var hasBinarySchemaAttr =
        HasAttributeByType_(symbol, typeof(BinarySchemaAttribute));
    var isSerializable =
        hasBinarySchemaAttr || ImplementsBinarySerializable_(symbol);

    var emitSections = new List<string>();
    var usedSections = new List<string>();
    var containerProvidedKeys = new HashSet<string>(StringComparer.Ordinal);
    var memberProvides = new List<MemberProvideEntry>();
    var requiredInjects = new List<RequiredInjectEntry>();
    var hasLocalSpaceBoundary =
        HasAttributeByType_(symbol, typeof(PositionScopeAttribute));

    foreach (var attrData in symbol.GetAttributes()) {
      if (attrData.AttributeClass?.IsType<WEmitQueueAtEndAttribute>() == true &&
          attrData.ConstructorArguments.Length >= 1 &&
          attrData.ConstructorArguments[0].Value is string name &&
          !string.IsNullOrWhiteSpace(name) &&
          !emitSections.Contains(name)) {
        emitSections.Add(name);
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
        if (IsReadOrReadLogicMethod_(methodSymbol) ||
            IsWriteOrWriteLogicMethod_(methodSymbol)) {
          ScanMethodInvocations_(
              methodSymbol,
              compilation,
              ref hasLocalSpaceBoundary,
              usedSections,
              emitSections,
              containerProvidedKeys,
              requiredInjects);
        }
        continue;
      }

      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }

      var currentOrdinal = memberOrdinal++;
      var memberType = member switch {
          IFieldSymbol field => field.Type,
          IPropertySymbol prop => prop.Type,
          _ => null,
      };

      // Check [Provide] before skipping [Ignore] so computed [Ignore] [Provide] members
      // export to subsequent sibling members and their descendants.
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

      if (HasAttributeByType_(member, typeof(InjectAttribute))) {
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
        if (attrData.AttributeClass?.IsType<WDeferToQueueAttribute>() == true &&
            attrData.ConstructorArguments.Length >= 1 &&
            attrData.ConstructorArguments[0].Value is string secName &&
            !string.IsNullOrWhiteSpace(secName)) {
          if (!usedSections.Contains(secName)) {
            usedSections.Add(secName);
          }
        } else if (attrData.AttributeClass?.IsType<WPointerToAttribute>() == true ||
                   attrData.AttributeClass?.IsType<WPointerToOrNullAttribute>() == true ||
                   attrData.AttributeClass?.IsType<PointersToElementsAttribute>() == true ||
                   attrData.AttributeClass?.IsType<PointersToElementsOrNullAttribute>() == true) {
          foreach (var namedArg in attrData.NamedArguments) {
            if (namedArg.Key == nameof(IWPointerToAttribute.BaseSection) &&
                namedArg.Value.Value is string baseSecName &&
                !string.IsNullOrWhiteSpace(baseSecName) &&
                !usedSections.Contains(baseSecName)) {
              usedSections.Add(baseSecName);
            }
          }
        } else if (attrData.AttributeClass?.IsType<UnionCaseAttribute>() == true &&
                   attrData.ConstructorArguments.Length == 2 &&
                   attrData.ConstructorArguments[1].Value is ITypeSymbol unionTarget) {
          memberUnionCases.Add(unionTarget);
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
        HasLocalSpaceBoundary = hasLocalSpaceBoundary,
        HasOpenBinarySerializableMember = hasOpenBinarySerializableMember,
        EmitSections = emitSections.ToEquatableArray(),
        UsedSections = usedSections.ToEquatableArray(),
        ContainerProvidedKeys =
            containerProvidedKeys.OrderBy(k => k, StringComparer.Ordinal).ToEquatableArray(),
        MemberProvides = memberProvides.ToEquatableArray(),
        RequiredInjects = requiredInjects.ToEquatableArray(),
        DirectChildren = children.ToEquatableArray(),
        DomainBaseAndInterfaceKeys =
            domainBaseKeys.Distinct(StringComparer.Ordinal).ToEquatableArray(),
    });

    foreach (var extra in extraTypesToExtract) {
      ExtractRecursive_(extra, compilation, visited, results);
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
      List<INamedTypeSymbol> extraTypesToExtract) {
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
          extraTypesToExtract);
      return;
    }

    if (typeSymbol is not INamedTypeSymbol namedType) {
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
          extraTypesToExtract);
      return;
    }

    var unwrapped = (INamedTypeSymbol) namedType.WithNullableAnnotation(
        NullableAnnotation.None);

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
            memberOrdinal);
        if (childSet.Add(childRef)) {
          children.Add(childRef);
        }

        // Expand constructed generic or referenced IBinary/BinarySchema types.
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
          extraTypesToExtract);
    }
  }

  private static void ScanMethodInvocations_(
      IMethodSymbol methodSymbol,
      Compilation compilation,
      ref bool hasLocalSpaceBoundary,
      List<string> usedSections,
      List<string> emitSections,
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
          case nameof(IBinaryWriter.AddToSection): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName) &&
                !usedSections.Contains(secName)) {
              usedSections.Add(secName);
            }
            break;
          }
          case nameof(IBinaryWriter.PopAndEmitSectionScope): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName) &&
                !emitSections.Contains(secName)) {
              emitSections.Add(secName);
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
                  reqType.Name));
            }
            break;
          }
        }
      }
    }
  }

  private static bool IsReadOrReadLogicMethod_(IMethodSymbol methodSymbol) {
    if (HasAttributeByType_(methodSymbol, typeof(ReadLogicAttribute))) {
      return true;
    }

    return methodSymbol.Name == nameof(IBinaryDeserializable.Read) &&
           methodSymbol.Parameters.Length == 1 &&
           methodSymbol.Parameters[0].Type.IsType<IBinaryReader>();
  }

  private static bool IsWriteOrWriteLogicMethod_(IMethodSymbol methodSymbol) {
    if (HasAttributeByType_(methodSymbol, typeof(WriteLogicAttribute))) {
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
       symbol.TypeKind == TypeKind.Struct && symbol.SpecialType == SpecialType.System_ValueType ||
       symbol.IsType<IBinary>() ||
       symbol.IsType<IBinarySerializable>() ||
       symbol.IsType<IBinaryDeserializable>() ||
       symbol.IsType<IBinaryConvertible>() ||
       (symbol.SpecialType == SpecialType.System_ValueType);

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

  public static string GetTypeKey_(ITypeSymbol symbol)
    => symbol.WithNullableAnnotation(NullableAnnotation.None)
             .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
