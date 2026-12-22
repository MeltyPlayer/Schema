using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.parser;

internal static class ReadNewParser {
  public sealed record PreAnalysis(
      bool UsesReadNewConstruction,
      bool NeedsRead,
      bool NeedsInstanceRead,
      bool NeedsStaticReadNew,
      bool HasParameterlessCtor,
      IMethodSymbol? PrimaryCtor,
      HashSet<string> CtorCandidateMemberNames,
      bool TreatInitOnlyAsWritable);

  public static PreAnalysis AnalyzePreMemberParse(INamedTypeSymbol containerSymbol) {
    var implementsInstanceDeser = containerSymbol.Implements<IBinaryDeserializable>();
    var implementsGenericDeser = containerSymbol.ImplementsGenericBinaryDeserializable();
    var hasReadMethod = containerSymbol.MemberNames.Any(m => m == "Read");
    var hasReadNewMethod = containerSymbol.MemberNames.Any(m => m == "ReadNew");

    var hasRequiredWithoutSetsCtor =
        !HasSetsRequiredMembersParameterlessCtor_(containerSymbol) &&
        HasRequiredMember_(containerSymbol);
    var needsInstanceRead = implementsInstanceDeser && !hasReadMethod;
    var needsStaticReadNew =
        ((implementsInstanceDeser && !hasRequiredWithoutSetsCtor) || implementsGenericDeser) &&
        !containerSymbol.IsAbstractClass() &&
        !hasReadNewMethod;
    var needsRead = needsInstanceRead || needsStaticReadNew;

    var hasParameterlessCtor =
        containerSymbol.IsValueType ||
        GetCandidateConstructors_(containerSymbol).Any(c => c.Parameters.Length == 0);

    var primaryCtor = FindPrimaryConstructor_(containerSymbol);
    var hasInitOnlyProperty = HasNonIgnoredInitOnlyProperty_(containerSymbol);

    var ctorCandidateNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if (primaryCtor != null) {
      foreach (var p in primaryCtor.Parameters) {
        if (!p.HasAttribute<InjectFromContextAttribute>()) {
          ctorCandidateNames.Add(p.Name);
        }
      }
    } else if (!hasParameterlessCtor ||
               (containerSymbol.IsValueType && HasReadOnlySerializedMember_(containerSymbol))) {
      foreach (var ctor in GetCandidateConstructors_(containerSymbol)) {
        foreach (var p in ctor.Parameters) {
          if (!p.HasAttribute<InjectFromContextAttribute>()) {
            ctorCandidateNames.Add(p.Name);
          }
        }
      }
    }

    var switchTagMemberNames = SwitchTagParser.CollectSwitchTagMemberNames(containerSymbol);
    var injectedMemberNames = new HashSet<string>(
        containerSymbol.GetMembers()
                       .Where(m => m is IPropertySymbol or IFieldSymbol &&
                                   !m.IsStatic &&
                                   m.HasAttribute<InjectFromContextAttribute>())
                       .Select(m => m.Name),
        StringComparer.OrdinalIgnoreCase);
    var serializableMemberNames = new HashSet<string>(
        containerSymbol.GetMembers()
                       .Where(m => m is IPropertySymbol or IFieldSymbol &&
                                   !m.IsStatic &&
                                   !m.HasAttribute<IgnoreAttribute>() &&
                                   !injectedMemberNames.Contains(m.Name) &&
                                   !switchTagMemberNames.Contains(m.Name))
                       .Select(m => m.Name)
                       .Concat(switchTagMemberNames),
        StringComparer.OrdinalIgnoreCase);

    static bool IsCtorParamMatched(
        IParameterSymbol p,
        HashSet<string> serializedNames,
        HashSet<string> injectedNames)
      => p.HasAttribute<InjectFromContextAttribute>() ||
         serializedNames.Contains(p.Name) ||
         injectedNames.Contains(p.Name);

    var hasMatchingPrimaryCtor =
        primaryCtor != null &&
        primaryCtor.Parameters.All(p => IsCtorParamMatched(p, serializableMemberNames, injectedMemberNames));
    var hasSerializedPrimaryCtorParam =
        hasMatchingPrimaryCtor &&
        primaryCtor!.Parameters.Any(p => !p.HasAttribute<InjectFromContextAttribute>() &&
                                         !injectedMemberNames.Contains(p.Name));

    var hasMatchingSerializedParameterizedCtor = false;
    if (primaryCtor == null &&
        (!hasParameterlessCtor ||
         (containerSymbol.IsValueType && HasReadOnlySerializedMember_(containerSymbol)))) {
      foreach (var ctor in GetCandidateConstructors_(containerSymbol)) {
        if (ctor.Parameters.Length > 0 &&
            ctor.Parameters.Any(p => !p.HasAttribute<InjectFromContextAttribute>() &&
                                     !injectedMemberNames.Contains(p.Name)) &&
            ctor.Parameters.All(p => IsCtorParamMatched(p, serializableMemberNames, injectedMemberNames))) {
          hasMatchingSerializedParameterizedCtor = true;
          break;
        }
      }
    }

    var usesReadNewConstruction =
        !containerSymbol.IsAbstractClass() &&
        needsRead &&
        (hasSerializedPrimaryCtorParam ||
         (hasMatchingPrimaryCtor && containerSymbol.IsRecord) ||
         hasInitOnlyProperty ||
         !implementsInstanceDeser ||
         hasMatchingSerializedParameterizedCtor);

    return new PreAnalysis(
        UsesReadNewConstruction: usesReadNewConstruction,
        NeedsRead: needsRead,
        NeedsInstanceRead: needsInstanceRead,
        NeedsStaticReadNew: needsStaticReadNew,
        HasParameterlessCtor: hasParameterlessCtor,
        PrimaryCtor: primaryCtor,
        CtorCandidateMemberNames: ctorCandidateNames,
        TreatInitOnlyAsWritable: usesReadNewConstruction || hasInitOnlyProperty);
  }

  public static ReadNewModel? FinalizeAndBuildModel(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      PreAnalysis pre,
      IReadOnlyList<ISchemaMember> members,
      IReadOnlyList<InjectMemberModel> injectedMembers,
      int containerProvidesCount,
      SwitchTagMemberModel? switchTagMember = null,
      DiConstructorModel? pureDiCtor = null) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    if (!pre.NeedsRead) {
      return null;
    }

    if (!pre.UsesReadNewConstruction) {
      var hasPureDiCtor = pureDiCtor is { HasDiConstructor: true, IsValid: true };
      var hasInvalidMixedDiCtor =
          !containerSymbol.IsAbstractClass() &&
          !pre.HasParameterlessCtor &&
          pureDiCtor == null &&
          attributes.DiConstructorParser.HasAnyInjectParameter(containerSymbol);
      return new ReadNewModel(
          UsesReadNewConstruction: false,
          NeedsExplicitInterfaceReadStub: false,
          NeedsStaticReadNewWrapper: pre.NeedsStaticReadNew &&
                                     (pre.HasParameterlessCtor || hasPureDiCtor),
          ConstructorParams: EquatableArray<ReadNewConstructorParamModel>.Empty,
          InitializerMemberNames: EquatableArray<string>.Empty,
          HasMissingConstructor: hasInvalidMixedDiCtor,
          NeedsInstanceRead: pre.NeedsInstanceRead);
    }

    var assignableMembers = new Dictionary<string, (string ExactName, bool IsInjected)>(
        StringComparer.OrdinalIgnoreCase);
    var initOrSetMembers = new HashSet<string>(StringComparer.Ordinal);
    foreach (var member in members) {
      if (member is ISchemaValueMember { IsSkipped: false } vm &&
          !vm.MemberType.IsReadOnly &&
          !vm.IsPosition) {
        assignableMembers[vm.Name] = (vm.Name, false);
        if (HasSetterOrNonReadOnlyField_(containerSymbol, vm.Name)) {
          initOrSetMembers.Add(vm.Name);
        }
      } else if (member is ISchemaValueMember { IsSkipped: false, IsPosition: true } posVm &&
                 HasSetterOrNonReadOnlyField_(containerSymbol, posVm.Name)) {
        assignableMembers[posVm.Name] = (posVm.Name, false);
        initOrSetMembers.Add(posVm.Name);
      }
    }
    foreach (var inject in injectedMembers) {
      if (inject.CanAssignInReadNew) {
        assignableMembers[inject.Name] = (inject.Name, true);
        if (HasSetterOrNonReadOnlyField_(containerSymbol, inject.Name)) {
          initOrSetMembers.Add(inject.Name);
        }
      }
    }
    if (switchTagMember is { CanAssignInReadNew: true, HasMultipleSwitchTags: false } st) {
      assignableMembers[st.Name] = (st.Name, false);
      if (st.HasPropertyOrField &&
          HasSetterOrNonReadOnlyField_(containerSymbol, st.Name)) {
        initOrSetMembers.Add(st.Name);
      }
    }

    IMethodSymbol? chosenCtor = null;
    var ctorParams = new List<ReadNewConstructorParamModel>();
    var hasMissingCtor = false;

    if (pre.PrimaryCtor != null) {
      chosenCtor = pre.PrimaryCtor;
      if (!TryMatchCtorParams_(containerSymbol, chosenCtor, assignableMembers, ctorParams)) {
        hasMissingCtor = true;
      }
    } else if (!pre.HasParameterlessCtor ||
               (containerSymbol.IsValueType && HasReadOnlySerializedMember_(containerSymbol))) {
      var candidateCtors = GetCandidateConstructors_(containerSymbol)
          .Where(c => c.Parameters.Length > 0)
          .OrderByDescending(c => c.Parameters.Length)
          .ToList();
      foreach (var ctor in candidateCtors) {
        var matched = new List<ReadNewConstructorParamModel>();
        if (TryMatchCtorParams_(containerSymbol, ctor, assignableMembers, matched)) {
          chosenCtor = ctor;
          ctorParams = matched;
          break;
        }
      }
      if (chosenCtor == null && !pre.HasParameterlessCtor) {
        hasMissingCtor = true;
      }
    }

    var passedInCtor = new HashSet<string>(
        ctorParams.Select(p => p.MemberName),
        StringComparer.Ordinal);
    var initMemberNames = initOrSetMembers
        .Where(name => !passedInCtor.Contains(name))
        .ToEquatableArray();

    var hasSelfProvideError = containerProvidesCount > 0;
    var hasChildParentCycleError = false;
    var hasNonStaticMethodError = false;
    var hasReadLogicError = false;
    var hasReadOnlyFixedArrayError = false;

    foreach (var member in members) {
      if (member is ISchemaMethodMember { IsReadLogic: true }) {
        hasReadLogicError = true;
      }

      if (member is not ISchemaValueMember { IsSkipped: false } vm) {
        continue;
      }

      if (!vm.IsPosition &&
          !passedInCtor.Contains(vm.Name) &&
          vm.MemberType is ISequenceMemberType {
              IsReadOnly: true,
              SequenceType: SequenceType.MUTABLE_ARRAY or SequenceType.MEMORY,
              LengthSourceType: SequenceCountType.ReadOnly,
          }) {
        hasReadOnlyFixedArrayError = true;
      }

      if (ReferencesChildOfParent_(vm.MemberType)) {
        hasChildParentCycleError = true;
      }

      foreach (var assertModel in vm.AssertMethods) {
        if (assertModel.IsValid && !assertModel.IsStatic) {
          hasNonStaticMethodError = true;
        }
      }

      if (vm.MemberType is ISequenceMemberType {
              Until: { IsPredicate: true, IsPredicateStatic: false }
          }) {
        hasNonStaticMethodError = true;
      }
    }

    var needsExplicitInterfaceReadStub =
        DirectlyImplementsInstanceDeserializable_(containerSymbol) &&
        containerSymbol.MemberNames.All(m => m != "Read");

    return new ReadNewModel(
        UsesReadNewConstruction: true,
        NeedsExplicitInterfaceReadStub: needsExplicitInterfaceReadStub,
        NeedsStaticReadNewWrapper: false,
        ConstructorParams: ctorParams.ToEquatableArray(),
        InitializerMemberNames: initMemberNames,
        HasMissingConstructor: hasMissingCtor,
        HasSelfProvideError: hasSelfProvideError,
        HasChildParentCycleError: hasChildParentCycleError,
        HasNonStaticMethodError: hasNonStaticMethodError,
        HasReadLogicError: hasReadLogicError,
        HasReadOnlyFixedArrayError: hasReadOnlyFixedArrayError,
        NeedsInstanceRead: pre.NeedsInstanceRead);
  }

  private static bool TryMatchCtorParams_(
      INamedTypeSymbol containerSymbol,
      IMethodSymbol ctor,
      Dictionary<string, (string ExactName, bool IsInjected)> assignableMembers,
      List<ReadNewConstructorParamModel> matched) {
    foreach (var param in ctor.Parameters) {
      if (param.HasAttribute<InjectFromContextAttribute>()) {
        if (assignableMembers.TryGetValue(param.Name, out var target) &&
            target.IsInjected) {
          matched.Add(new ReadNewConstructorParamModel(
              param.Name,
              target.ExactName,
              IsInjected: true));
        } else {
          matched.Add(new ReadNewConstructorParamModel(
              param.Name,
              param.Name,
              IsInjected: true,
              DiParam: DiConstructorParser.ParseParameter(param, containerSymbol)));
        }
        continue;
      }

      if (!assignableMembers.TryGetValue(param.Name, out var matchedTarget)) {
        return false;
      }
      matched.Add(new ReadNewConstructorParamModel(
          param.Name,
          matchedTarget.ExactName,
          matchedTarget.IsInjected));
    }
    return true;
  }

  private static IEnumerable<IMethodSymbol> GetCandidateConstructors_(
      INamedTypeSymbol containerSymbol) {
    foreach (var ctor in containerSymbol.InstanceConstructors) {
      if (ctor.IsStatic) {
        continue;
      }
      if (containerSymbol.IsRecord &&
          ctor.Parameters.Length == 1 &&
          SymbolEqualityComparer.Default.Equals(
              ctor.Parameters[0].Type,
              containerSymbol)) {
        continue;
      }
      yield return ctor;
    }
  }

  private static bool DirectlyImplementsInstanceDeserializable_(
      INamedTypeSymbol containerSymbol) {
    foreach (var iface in containerSymbol.Interfaces) {
      if (iface.Implements<IBinaryDeserializable>()) {
        return true;
      }
    }
    return false;
  }

  private static IMethodSymbol? FindPrimaryConstructor_(INamedTypeSymbol containerSymbol) {
    ParameterListSyntax? primaryParams = null;
    var isRecordPrimary = false;
    foreach (var syntaxRef in containerSymbol.DeclaringSyntaxReferences) {
      var syntax = syntaxRef.GetSyntax();
      if (syntax is RecordDeclarationSyntax {
              ParameterList: { Parameters.Count: > 0 } rplist
          }) {
        primaryParams = rplist;
        isRecordPrimary = true;
        break;
      }
      if (syntax is TypeDeclarationSyntax &&
          syntax.ChildNodes().OfType<ParameterListSyntax>().FirstOrDefault() is {
              Parameters.Count: > 0
          } plist) {
        primaryParams = plist;
        break;
      }
    }
    if (primaryParams == null) {
      return null;
    }

    if (!isRecordPrimary) {
      var switchTagParamNames = SwitchTagParser.CollectSwitchTagMemberNames(containerSymbol);
      var serializableMemberNames = new HashSet<string>(
          containerSymbol.GetMembers()
                         .Where(m => m is IPropertySymbol or IFieldSymbol &&
                                     !m.IsStatic &&
                                     !m.HasAttribute<IgnoreAttribute>() &&
                                     !switchTagParamNames.Contains(m.Name))
                         .Select(m => m.Name)
                         .Concat(switchTagParamNames),
          StringComparer.OrdinalIgnoreCase);
      foreach (var p in primaryParams.Parameters) {
        var matchedParam = paramListFromSymbolOrSyntax(containerSymbol, p);
        if (!matchedParam && !serializableMemberNames.Contains(p.Identifier.ValueText)) {
          return null;
        }
      }
    }

    static bool paramListFromSymbolOrSyntax(
        INamedTypeSymbol owner,
        ParameterSyntax pSyntax)
      => DiConstructorParser.FindPrimaryConstructorSymbol(owner)?.Parameters
             .Any(p => p.Name == pSyntax.Identifier.ValueText &&
                       p.HasAttribute<InjectFromContextAttribute>()) == true;

    var paramCount = primaryParams.Parameters.Count;
    foreach (var ctor in GetCandidateConstructors_(containerSymbol)) {
      if (ctor.Parameters.Length != paramCount) {
        continue;
      }
      var allMatch = true;
      for (var i = 0; i < paramCount; ++i) {
        if (ctor.Parameters[i].Name != primaryParams.Parameters[i].Identifier.ValueText) {
          allMatch = false;
          break;
        }
      }
      if (allMatch) {
        return ctor;
      }
    }
    return null;
  }

  private static bool HasRequiredMember_(INamedTypeSymbol containerSymbol) {
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var member in current.GetMembers()) {
        if (member.IsStatic || member is not (IPropertySymbol or IFieldSymbol)) {
          continue;
        }
        if (IsRequiredMember_(member)) {
          return true;
        }
      }
      current = current.BaseType;
    }
    return false;
  }

  private static bool IsRequiredMember_(ISymbol member) {
    if (member.GetAttributes().Any(
            a => a.AttributeClass?.Name == "RequiredMemberAttribute")) {
      return true;
    }

    foreach (var syntaxRef in member.DeclaringSyntaxReferences) {
      var node = syntaxRef.GetSyntax();
      var modifiers = node switch {
          PropertyDeclarationSyntax prop => prop.Modifiers,
          FieldDeclarationSyntax field => field.Modifiers,
          VariableDeclaratorSyntax {
              Parent: VariableDeclarationSyntax { Parent: FieldDeclarationSyntax field }
          } => field.Modifiers,
          _ => default,
      };
      if (modifiers.Any(m => m.IsKind(SyntaxKind.RequiredKeyword))) {
        return true;
      }
    }
    return false;
  }

  private static bool HasSetsRequiredMembersParameterlessCtor_(
      INamedTypeSymbol containerSymbol) {
    foreach (var ctor in GetCandidateConstructors_(containerSymbol)) {
      if (ctor.Parameters.Length == 0 &&
          ctor.GetAttributes().Any(
              a => a.AttributeClass?.Name == "SetsRequiredMembersAttribute")) {
        return true;
      }
    }
    return false;
  }

  private static bool HasReadOnlySerializedMember_(INamedTypeSymbol containerSymbol) {
    foreach (var member in containerSymbol.GetMembers()) {
      if (member.IsStatic ||
          member.HasAttribute<IgnoreAttribute>() ||
          member.HasAttribute<InjectFromContextAttribute>()) {
        continue;
      }
      if (member is IPropertySymbol prop && !prop.IsIndexer && prop.SetMethod == null) {
        return true;
      }
      if (member is IFieldSymbol field && field.IsReadOnly) {
        return true;
      }
    }
    return false;
  }

  private static bool HasNonIgnoredInitOnlyProperty_(INamedTypeSymbol containerSymbol) {
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var prop in current.GetMembers().OfType<IPropertySymbol>()) {
        if (prop.IsStatic || prop.IsIndexer) {
          continue;
        }
        if (current.IsRecord && prop.Name == "EqualityContract") {
          continue;
        }
        if (prop.HasAttribute<IgnoreAttribute>()) {
          continue;
        }
        if (prop.SetMethod is { IsInitOnly: true }) {
          return true;
        }
      }
      current = current.BaseType;
    }
    return false;
  }

  private static bool HasSetterOrNonReadOnlyField_(
      INamedTypeSymbol containerSymbol,
      string memberName) {
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var sym in current.GetMembers(memberName)) {
        if (sym is IPropertySymbol prop && prop.SetMethod != null) {
          return true;
        }
        if (sym is IFieldSymbol field && !field.IsReadOnly) {
          return true;
        }
      }
      current = current.BaseType;
    }
    return false;
  }

  private static bool ReferencesChildOfParent_(IMemberType memberType) => memberType switch {
      IContainerMemberType { IsChild: true } => true,
      ISequenceMemberType seq => ReferencesChildOfParent_(seq.ElementType),
      IUnionMemberType union => union.Cases.Any(c => c.IsTargetChild) ||
                                union.DefaultCase is { IsTargetChild: true },
      _ => false,
  };
}
