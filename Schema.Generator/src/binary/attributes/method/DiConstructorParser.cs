using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.validators;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal static class DiConstructorParser {
  public static Dictionary<string, IParameterSymbol> GetPrimaryCtorInjectedParams(
      INamedTypeSymbol containerSymbol) {
    var result = new Dictionary<string, IParameterSymbol>(StringComparer.Ordinal);
    var primaryCtor = FindPrimaryConstructorSymbol(containerSymbol);
    if (primaryCtor == null) {
      return result;
    }

    foreach (var param in primaryCtor.Parameters) {
      if (param.HasAttribute<InjectFromContextAttribute>()) {
        result[param.Name] = param;
      }
    }
    return result;
  }

  public static IMethodSymbol? FindPrimaryConstructorSymbol(
      INamedTypeSymbol containerSymbol) {
    foreach (var syntaxRef in containerSymbol.DeclaringSyntaxReferences) {
      var syntax = syntaxRef.GetSyntax();
      Microsoft.CodeAnalysis.CSharp.Syntax.ParameterListSyntax? plist = syntax switch {
          Microsoft.CodeAnalysis.CSharp.Syntax.RecordDeclarationSyntax {
              ParameterList: { Parameters.Count: > 0 } rplist
          } => rplist,
          Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax t =>
              t.ChildNodes()
               .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ParameterListSyntax>()
               .FirstOrDefault(p => p.Parameters.Count > 0),
          _ => null,
      };
      if (plist == null) {
        continue;
      }

      var paramCount = plist.Parameters.Count;
      foreach (var ctor in GetCandidateConstructors(containerSymbol)) {
        if (ctor.Parameters.Length != paramCount) {
          continue;
        }
        var allMatch = true;
        for (var i = 0; i < paramCount; ++i) {
          if (ctor.Parameters[i].Name != plist.Parameters[i].Identifier.ValueText) {
            allMatch = false;
            break;
          }
        }
        if (allMatch) {
          return ctor;
        }
      }
    }
    return null;
  }

  public static bool HasAnyInjectParameter(INamedTypeSymbol typeSymbol) {
    foreach (var ctor in GetCandidateConstructors(typeSymbol)) {
      if (ctor.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>())) {
        return true;
      }
    }
    return false;
  }

  public static bool HasAccessibleParameterlessConstructor(
      INamedTypeSymbol targetType,
      INamedTypeSymbol? referencingContainer = null)
    => targetType.TypeKind != TypeKind.Class ||
       targetType.IsAbstract ||
       GetCandidateConstructors(targetType).Any(c =>
           c.Parameters.Length == 0 &&
           IsConstructorAccessibleFrom(c, referencingContainer));

  public static bool HasStaticReadNew(
      ITypeSymbol nonNullableTarget,
      bool usesReadNewOnly) {
    if (usesReadNewOnly || nonNullableTarget.ImplementsGenericBinaryDeserializable()) {
      return true;
    }

    if (!nonNullableTarget.IsBinaryDeserializable() ||
        !nonNullableTarget.HasAttribute<BinarySchemaAttribute>()) {
      return false;
    }

    if (nonNullableTarget is not INamedTypeSymbol named) {
      return true;
    }

    if (HasAccessibleParameterlessConstructor(named, referencingContainer: null)) {
      return true;
    }

    return TryParsePureContainerDiConstructor(named) is {
        HasDiConstructor: true,
        IsValid: true
    };
  }

  public static IEnumerable<IMethodSymbol> GetCandidateConstructors(
      INamedTypeSymbol typeSymbol) {
    foreach (var ctor in typeSymbol.InstanceConstructors) {
      if (ctor.IsStatic) {
        continue;
      }
      if (typeSymbol.IsRecord &&
          ctor.Parameters.Length == 1 &&
          SymbolEqualityComparer.Default.Equals(ctor.Parameters[0].Type, typeSymbol)) {
        continue;
      }
      yield return ctor;
    }
  }

  public static bool IsConstructorAccessibleFrom(
      IMethodSymbol ctor,
      INamedTypeSymbol? referencingContainer) {
    switch (ctor.DeclaredAccessibility) {
      case Accessibility.Public:
      case Accessibility.Internal:
      case Accessibility.ProtectedOrInternal:
        return true;
      case Accessibility.Private:
      case Accessibility.Protected:
      case Accessibility.ProtectedAndInternal:
        if (referencingContainer == null) {
          return false;
        }
        return IsTypeWithin(referencingContainer, ctor.ContainingType) ||
               IsTypeWithin(ctor.ContainingType, referencingContainer);
      default:
        return false;
    }
  }

  private static bool IsTypeWithin(
      INamedTypeSymbol inner,
      INamedTypeSymbol outer) {
    for (var cur = inner; cur != null; cur = cur.ContainingType) {
      if (SymbolEqualityComparer.Default.Equals(cur, outer)) {
        return true;
      }
    }
    return false;
  }

  public static DiConstructorModel ParseHelperDiConstructor(
      INamedTypeSymbol helperType,
      INamedTypeSymbol referencingContainer) {
    var ctors = GetCandidateConstructors(helperType).ToArray();
    var diCtors = ctors
        .Where(c => c.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>()))
        .ToArray();

    if (diCtors.Length > 1) {
      return new DiConstructorModel(
          HasDiConstructor: true,
          IsAccessible: false,
          Params: EquatableArray<DiConstructorParamModel>.Empty,
          Error: DiConstructorError.AMBIGUOUS_DI_CONSTRUCTORS);
    }

    if (diCtors.Length == 1) {
      var diCtor = diCtors[0];
      var isAccessible = IsConstructorAccessibleFrom(diCtor, referencingContainer);
      if (diCtor.Parameters.Any(p => !p.HasAttribute<InjectFromContextAttribute>())) {
        return new DiConstructorModel(
            HasDiConstructor: true,
            IsAccessible: isAccessible,
            Params: EquatableArray<DiConstructorParamModel>.Empty,
            Error: DiConstructorError.UNANNOTATED_PARAMS_IN_DI_CONSTRUCTOR);
      }

      var parsedParams = ParseParameters(diCtor, referencingContainer);
      return new DiConstructorModel(
          HasDiConstructor: true,
          IsAccessible: isAccessible,
          Params: parsedParams);
    }

    var hasParamless = HasAccessibleParameterlessConstructor(helperType, referencingContainer);
    return new DiConstructorModel(
        HasDiConstructor: false,
        IsAccessible: hasParamless,
        Params: EquatableArray<DiConstructorParamModel>.Empty,
        Error: hasParamless
            ? DiConstructorError.NONE
            : DiConstructorError.NO_VALID_CONSTRUCTOR);
  }

  public static DiConstructorModel? TryParsePureContainerDiConstructor(
      INamedTypeSymbol targetContainer,
      INamedTypeSymbol? referencingContainer = null) {
    var formatContainer = referencingContainer ?? targetContainer;
    var ctors = GetCandidateConstructors(targetContainer).ToArray();
    var diCtors = ctors
        .Where(c => c.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>()))
        .ToArray();

    if (diCtors.Length > 1) {
      return new DiConstructorModel(
          HasDiConstructor: true,
          IsAccessible: false,
          Params: EquatableArray<DiConstructorParamModel>.Empty,
          Error: DiConstructorError.AMBIGUOUS_DI_CONSTRUCTORS);
    }

    if (diCtors.Length == 0) {
      return null;
    }

    var diCtor = diCtors[0];
    if (diCtor.Parameters.Length == 0 ||
        !diCtor.Parameters.All(p => p.HasAttribute<InjectFromContextAttribute>())) {
      return null;
    }

    return new DiConstructorModel(
        HasDiConstructor: true,
        IsAccessible: IsConstructorAccessibleFrom(diCtor, formatContainer),
        Params: ParseParameters(diCtor, formatContainer));
  }

  public static DiConstructorModel? TryParseContainerDiConstructor(
      INamedTypeSymbol targetContainer,
      INamedTypeSymbol referencingContainer) {
    var diCtors = GetCandidateConstructors(targetContainer)
        .Where(c => c.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>()))
        .ToArray();

    if (diCtors.Length != 1) {
      return diCtors.Length > 1
          ? new DiConstructorModel(
              HasDiConstructor: true,
              IsAccessible: false,
              Params: EquatableArray<DiConstructorParamModel>.Empty,
              Error: DiConstructorError.AMBIGUOUS_DI_CONSTRUCTORS)
          : null;
    }

    var diCtor = diCtors[0];
    if (!diCtor.Parameters.All(p => p.HasAttribute<InjectFromContextAttribute>())) {
      return null;
    }

    return new DiConstructorModel(
        HasDiConstructor: true,
        IsAccessible: IsConstructorAccessibleFrom(diCtor, referencingContainer),
        Params: ParseParameters(diCtor, referencingContainer));
  }

  public static bool TryUnwrapNullableInjectType(
      ITypeSymbol typeSymbol,
      out ITypeSymbol unwrappedType,
      out bool isNullable) {
    unwrappedType = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    isNullable = false;
    if (typeSymbol is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableVal) {
      unwrappedType = nullableVal.TypeArguments[0].WithNullableAnnotation(NullableAnnotation.None);
      isNullable = true;
      return true;
    }

    if (typeSymbol.NullableAnnotation == NullableAnnotation.Annotated) {
      isNullable = true;
      return true;
    }

    return false;
  }

  public static EquatableArray<DiConstructorParamModel> ParseParameters(
      IMethodSymbol ctor,
      INamedTypeSymbol formatRelativeTo) {
    var list = new List<DiConstructorParamModel>(ctor.Parameters.Length);
    foreach (var param in ctor.Parameters) {
      if (!param.HasAttribute<InjectFromContextAttribute>()) {
        continue;
      }

      list.Add(ParseParameter(param, formatRelativeTo));
    }
    return list.ToEquatableArray();
  }

  public static DiConstructorParamModel ParseParameter(
      IParameterSymbol param,
      INamedTypeSymbol formatRelativeTo) {
    TryUnwrapNullableInjectType(param.Type, out var unwrapped, out var isNullable);
    var qualifiedTypeName = unwrapped is INamedTypeSymbol namedTarget
        ? formatRelativeTo.GetQualifiedNameFromCurrentSymbol(namedTarget)
        : unwrapped.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    var injectKey = SchemaKeyModel.None;
    var hasInvalidKey = false;
    var hasDuplicateKey = false;
    foreach (var attrData in param.GetAttributeData<InjectFromContextAttribute>()) {
      SchemaKeyParser.TryParseInjectAttribute(attrData, out var parsedKey, out var err);
      if (err == KeyParseError.NONE) {
        injectKey = parsedKey;
      } else if (err == KeyParseError.INVALID_KEY) {
        hasInvalidKey = true;
      } else if (err == KeyParseError.DUPLICATE_KEY) {
        hasDuplicateKey = true;
      }
      break;
    }

    var targetsMarker = ProvideValidator.IsMarkerType(param.Type);
    return new DiConstructorParamModel(
        ParameterName: param.Name,
        QualifiedTypeName: qualifiedTypeName,
        IsNullable: isNullable,
        IsValueType: param.Type.IsValueType,
        Key: injectKey,
        HasInvalidKey: hasInvalidKey,
        HasDuplicateKey: hasDuplicateKey,
        TargetsMarkerType: targetsMarker,
        RawTypeDisplayName: param.Type.ToDisplayString(),
        UnwrappedTypeKey: unwrapped.GetFullyQualifiedKey());
  }
}
