using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal static class ExtensionFeatureParsers {
  public static TransformModel? ParseTransform(
      IBetterSymbol targetSymbol,
      INamedTypeSymbol containerSymbol,
      string? memberName = null,
      bool usesReadNewConstruction = false) {
    var streamAttrData = targetSymbol.Symbol
                                     .GetAttributeData<StreamTransformAttribute>()
                                     .FirstOrDefault();
    var selectAttrData = targetSymbol.Symbol
                                     .GetAttributeData<SelectStreamTransformAttribute>()
                                     .FirstOrDefault();
    if (streamAttrData == null && selectAttrData == null) {
      return null;
    }

    if (streamAttrData != null && selectAttrData != null) {
      return new TransformModel(
          "",
          IsValid: false,
          HasConflictingAttributes: true);
    }

    if (selectAttrData != null) {
      var methodName =
          selectAttrData.ConstructorArguments.Length > 0
              ? selectAttrData.ConstructorArguments[0].Value as string
              : null;
      if (string.IsNullOrWhiteSpace(methodName)) {
        return new TransformModel(
            "",
            IsValid: false,
            Kind: TransformKind.SELECTOR_METHOD,
            SelectorMethodMissing: true);
      }

      var selectorMethod = FindTransformSelectorMethod_(
          containerSymbol,
          methodName!,
          out var foundAnyWithName);
      if (selectorMethod == null) {
        return new TransformModel(
            "",
            IsValid: false,
            Kind: TransformKind.SELECTOR_METHOD,
            SelectorMethodName: methodName,
            SelectorMethodMissing: !foundAnyWithName,
            SelectorInvalidSignature: foundAnyWithName);
      }

      var requiresStaticInReadNew =
          usesReadNewConstruction && !selectorMethod.IsStatic;
      return new TransformModel(
          "",
          IsValid: !requiresStaticInReadNew,
          Kind: TransformKind.SELECTOR_METHOD,
          SelectorMethodName: selectorMethod.Name,
          IsSelectorStatic: selectorMethod.IsStatic,
          SelectorRequiresStaticInReadNew: requiresStaticInReadNew);
    }

    if (!WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
            streamAttrData!,
            out var rawType) ||
        rawType == null) {
      return new TransformModel("", IsValid: false);
    }

    var transformType = rawType.AsNonNullable();
    var qualified = containerSymbol.GetQualifiedNameFromCurrentSymbol(transformType);
    DiConstructorModel? diCtor = null;
    var isTypeCompatible =
        transformType is INamedTypeSymbol named &&
        named.TypeKind is TypeKind.Class or TypeKind.Struct &&
        !named.IsAbstract &&
        !named.IsUnboundGenericType &&
        named.Implements<IStreamTransform>();
    if (isTypeCompatible && transformType is INamedTypeSymbol validNamed) {
      diCtor = DiConstructorParser.ParseHelperDiConstructor(
          validNamed,
          containerSymbol);
    }

    var isValid =
        isTypeCompatible &&
        diCtor is { IsValid: true } &&
        !diCtor.Params.Any(p => p.HasInvalidKey || p.HasDuplicateKey || p.TargetsMarkerType);
    var instKind = isValid &&
                   !diCtor!.HasDiConstructor &&
                   transformType is INamedTypeSymbol singletonNamed
        ? GetInstantiationKind_(singletonNamed)
        : StatelessInstantiationKind.NEW_INSTANCE;
    var singletonFieldName = instKind == StatelessInstantiationKind.STATIC_SINGLETON
        ? (memberName == null
            ? "__schemaTransform"
            : $"__schemaTransform_{memberName.TrimStart('@')}")
        : null;
    return new TransformModel(
        qualified,
        isValid,
        instKind,
        singletonFieldName,
        Kind: TransformKind.STATIC_TYPE,
        DiConstructor: diCtor);
  }

  public static ConverterMemberType? TryParseConverter(
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo,
      INamedTypeSymbol containerSymbol) {
    var attrData = memberSymbol.Symbol
                               .GetAttributeData<BinaryConverterAttribute>()
                               .FirstOrDefault();
    if (attrData == null) {
      return null;
    }

    var memberQualified =
        containerSymbol.GetQualifiedNameFromCurrentSymbol(memberTypeInfo.TypeSymbol);

    if (!WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
            attrData,
            out var rawConverterType) ||
        rawConverterType == null) {
      return new ConverterMemberType(
          memberTypeInfo.IsReadOnly,
          memberTypeInfo.IsNullable,
          memberQualified,
          "",
          IsConverterValid: false);
    }

    var converterType = rawConverterType.AsNonNullable();
    var converterQualified =
        containerSymbol.GetQualifiedNameFromCurrentSymbol(converterType);

    DiConstructorModel? diCtor = null;
    var isTypeCompatible = false;
    if (converterType is INamedTypeSymbol namedConverter &&
        namedConverter.TypeKind is TypeKind.Class or TypeKind.Struct &&
        !namedConverter.IsAbstract &&
        !namedConverter.IsUnboundGenericType) {
      isTypeCompatible = namedConverter.AllInterfaces.Any(iface =>
          iface.Name == "IBinaryConverter" &&
          iface.ContainingNamespace?.ToDisplayString() == "schema.binary" &&
          iface.TypeArguments.Length == 1 &&
          SymbolEqualityComparer.Default.Equals(
              iface.TypeArguments[0],
              memberTypeInfo.TypeSymbol));
      if (isTypeCompatible) {
        diCtor = DiConstructorParser.ParseHelperDiConstructor(
            namedConverter,
            containerSymbol);
      }
    }

    var isValid =
        isTypeCompatible &&
        diCtor is { IsValid: true } &&
        !diCtor.Params.Any(p => p.HasInvalidKey || p.HasDuplicateKey || p.TargetsMarkerType);
    var instKind = isValid &&
                   !diCtor!.HasDiConstructor &&
                   converterType is INamedTypeSymbol singletonNamed
        ? GetInstantiationKind_(singletonNamed)
        : StatelessInstantiationKind.NEW_INSTANCE;

    var singletonFieldName = instKind == StatelessInstantiationKind.STATIC_SINGLETON
        ? $"__schemaConverter_{memberSymbol.Name.TrimStart('@')}"
        : null;
    return new ConverterMemberType(
        memberTypeInfo.IsReadOnly,
        memberTypeInfo.IsNullable,
        memberQualified,
        converterQualified,
        IsConverterValid: isValid,
        InstantiationKind: instKind,
        SingletonFieldName: singletonFieldName,
        DiConstructor: diCtor);
  }

  public static IMemberType ParseChecksum(
      IBetterSymbol memberBetterSymbol,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      ITypeInfo memberTypeInfo,
      IMemberType memberType) {
    var attr = memberBetterSymbol.GetAttribute<WChecksumAttribute>();
    if (attr == null ||
        memberTypeInfo is not IIntegerTypeInfo ||
        memberType is not IntegerMemberType intMember) {
      return memberType;
    }

    var containerSymbol = containerBetterSymbol.TypedSymbol;
    var computeMethod = FindChecksumMethod_(containerSymbol, attr.ComputeMethodName);
    var hasInvalidCompute = computeMethod == null;
    var isComputeStatic = computeMethod?.IsStatic ?? false;
    var returnsLong =
        computeMethod?.ReturnType.SpecialType == SpecialType.System_Int64;

    var hasValidStart =
        AccessChainUtil.TryGetAccessChainForRelativeMember(
            NullDiagnosticReporter.INSTANCE,
            containerBetterSymbol,
            attr.StartMemberName,
            memberBetterSymbol.Name,
            assertOrder: false,
            assertAllUseSchema: true,
            out var startChain);

    IChain<IAccessChainNode>? endChain = null;
    var hasValidEnd = true;
    if (!string.IsNullOrWhiteSpace(attr.EndMember)) {
      hasValidEnd =
          AccessChainUtil.TryGetAccessChainForRelativeMember(
              NullDiagnosticReporter.INSTANCE,
              containerBetterSymbol,
              attr.EndMember!,
              memberBetterSymbol.Name,
              assertOrder: false,
              assertAllUseSchema: true,
              out endChain);
    }

    var hasInvalidTarget = !hasValidStart || !hasValidEnd;
    if (hasInvalidTarget || startChain == null) {
      return intMember with {
          Checksum = new ChecksumModel(
              attr.ComputeMethodName,
              isComputeStatic,
              returnsLong,
              startChain!,
              endChain,
              HasInvalidCompute: hasInvalidCompute,
              HasInvalidTarget: true),
      };
    }

    return intMember with {
        Checksum = new ChecksumModel(
            attr.ComputeMethodName,
            isComputeStatic,
            returnsLong,
            startChain,
            endChain,
            HasInvalidCompute: hasInvalidCompute,
            HasInvalidTarget: false),
    };
  }

  public static ValidateRangeModel? ParseValidateRange(
      IBetterSymbol memberSymbol,
      IMemberType memberType) {
    var attrData = memberSymbol.Symbol
                               .GetAttributeData<ValidateRangeAttribute>()
                               .FirstOrDefault();
    if (attrData == null || attrData.ConstructorArguments.Length != 2) {
      return null;
    }

    var minArg = attrData.ConstructorArguments[0].Value;
    var maxArg = attrData.ConstructorArguments[1].Value;
    if (minArg == null ||
        maxArg == null ||
        memberType is not IPrimitiveMemberType {
            PrimitiveType: not (SchemaPrimitiveType.Boolean
                            or SchemaPrimitiveType.Char
                            or SchemaPrimitiveType.Enum
                            or SchemaPrimitiveType.Undefined)
        }) {
      return new ValidateRangeModel("", "", IsValid: false);
    }

    if (!UntilHelper.TryFormatSentinelLiteral(minArg, memberType, out var minLit, out _) ||
        !UntilHelper.TryFormatSentinelLiteral(maxArg, memberType, out var maxLit, out _)) {
      return new ValidateRangeModel("", "", IsValid: false);
    }

    var isOrderedValid = true;
    try {
      if (minArg is float or double || maxArg is float or double) {
        var minD = Convert.ToDouble(minArg, CultureInfo.InvariantCulture);
        var maxD = Convert.ToDouble(maxArg, CultureInfo.InvariantCulture);
        if (double.IsNaN(minD) || double.IsNaN(maxD) || minD > maxD) {
          isOrderedValid = false;
        }
      } else {
        var minDec = Convert.ToDecimal(minArg, CultureInfo.InvariantCulture);
        var maxDec = Convert.ToDecimal(maxArg, CultureInfo.InvariantCulture);
        if (minDec > maxDec) {
          isOrderedValid = false;
        }
      }
    } catch {
      isOrderedValid = false;
    }

    return new ValidateRangeModel(minLit!, maxLit!, isOrderedValid);
  }

  public static EquatableArray<AssertMethodModel> ParseAssertMethods(
      IBetterSymbol targetSymbol,
      INamedTypeSymbol containerSymbol,
      ITypeSymbol? memberTypeSymbol) {
    var results = new List<AssertMethodModel>();
    foreach (var attr in targetSymbol.GetAttributes<AssertAttribute>()) {
      var methodName = attr.PredicateMethodName;
      if (string.IsNullOrWhiteSpace(methodName)) {
        results.Add(new AssertMethodModel("", false, false, IsValid: false));
        continue;
      }

      var matched = FindAssertMethod_(containerSymbol, methodName, memberTypeSymbol);
      if (matched == null) {
        results.Add(new AssertMethodModel(methodName, false, false, IsValid: false));
      } else {
        results.Add(new AssertMethodModel(
            matched.Name,
            matched.Parameters.Length == 1,
            matched.IsStatic,
            IsValid: true));
      }
    }
    return results.ToEquatableArray();
  }

  private static IMethodSymbol? FindChecksumMethod_(
      INamedTypeSymbol containerSymbol,
      string methodName) {
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var m in current.GetMembers(methodName).OfType<IMethodSymbol>()) {
        if (!IsMethodAccessible_(m, containerSymbol)) {
          continue;
        }
        if (m.Parameters.Length == 1 &&
            m.Parameters[0].RefKind == RefKind.None &&
            m.Parameters[0].Type is INamedTypeSymbol { Name: "ReadOnlySpan", TypeArguments.Length: 1 } spanType &&
            spanType.TypeArguments[0].SpecialType == SpecialType.System_Byte &&
            m.ReturnType.SpecialType is SpecialType.System_Byte
                                     or SpecialType.System_SByte
                                     or SpecialType.System_Int16
                                     or SpecialType.System_UInt16
                                     or SpecialType.System_Int32
                                     or SpecialType.System_UInt32
                                     or SpecialType.System_Int64
                                     or SpecialType.System_UInt64) {
          return m;
        }
      }
      current = current.BaseType;
    }
    return null;
  }

  private static IMethodSymbol? FindAssertMethod_(
      INamedTypeSymbol containerSymbol,
      string methodName,
      ITypeSymbol? memberTypeSymbol) {
    IMethodSymbol? fallbackZeroArg = null;
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var m in current.GetMembers(methodName).OfType<IMethodSymbol>()) {
        if (!IsMethodAccessible_(m, containerSymbol) ||
            m.ReturnType.SpecialType != SpecialType.System_Boolean) {
          continue;
        }

        if (memberTypeSymbol != null &&
            m.Parameters.Length == 1 &&
            m.Parameters[0].RefKind == RefKind.None &&
            SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, memberTypeSymbol)) {
          return m;
        }

        if (m.Parameters.Length == 0 && fallbackZeroArg == null) {
          fallbackZeroArg = m;
        }
      }
      current = current.BaseType;
    }
    return fallbackZeroArg;
  }

  private static IMethodSymbol? FindTransformSelectorMethod_(
      INamedTypeSymbol containerSymbol,
      string methodName,
      out bool foundAnyWithName) {
    foundAnyWithName = false;
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var m in current.GetMembers(methodName).OfType<IMethodSymbol>()) {
        if (!IsMethodAccessible_(m, containerSymbol)) {
          continue;
        }
        foundAnyWithName = true;
        if (m.Parameters.Length == 0 &&
            m.ReturnType is INamedTypeSymbol retNamed) {
          var nonNullRet = retNamed.WithNullableAnnotation(NullableAnnotation.None);
          if (nonNullRet.IsType<IStreamTransform>() ||
              nonNullRet.Implements<IStreamTransform>()) {
            return m;
          }
        }
      }
      current = current.BaseType;
    }
    return null;
  }

  private static bool IsMethodAccessible_(
      IMethodSymbol method,
      INamedTypeSymbol referencingContainer) {
    switch (method.DeclaredAccessibility) {
      case Accessibility.Public:
      case Accessibility.Internal:
      case Accessibility.ProtectedOrInternal:
        return true;
      case Accessibility.Protected:
        for (var cur = referencingContainer; cur != null; cur = cur.BaseType) {
          if (SymbolEqualityComparer.Default.Equals(cur, method.ContainingType)) {
            return true;
          }
        }
        return false;
      case Accessibility.Private:
        return SymbolEqualityComparer.Default.Equals(method.ContainingType, referencingContainer);
      default:
        return false;
    }
  }

  private static StatelessInstantiationKind GetInstantiationKind_(
      INamedTypeSymbol namedType) {
    var hasZeroFields = HasZeroInstanceFields_(namedType);
    if (!hasZeroFields) {
      return StatelessInstantiationKind.NEW_INSTANCE;
    }

    if (namedType.TypeKind == TypeKind.Struct) {
      var hasExplicitCtor = namedType.InstanceConstructors.Any(
          c => c.Parameters.Length == 0 && !c.IsImplicitlyDeclared);
      return hasExplicitCtor
          ? StatelessInstantiationKind.NEW_INSTANCE
          : StatelessInstantiationKind.DEFAULT_STRUCT;
    }

    return StatelessInstantiationKind.STATIC_SINGLETON;
  }

  private static bool HasZeroInstanceFields_(INamedTypeSymbol namedType) {
    for (var current = namedType;
         current != null && current.SpecialType != SpecialType.System_Object;
         current = current.BaseType) {
      foreach (var member in current.GetMembers()) {
        if (member is IFieldSymbol { IsStatic: false }) {
          return false;
        }
      }
    }
    return true;
  }
}
