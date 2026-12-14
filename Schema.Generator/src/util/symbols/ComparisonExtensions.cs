using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;


namespace schema.util.symbols;

public static class ComparisonExtensions {
  private static readonly ConcurrentDictionary<Type, (string Name, int Arity)>
      TYPE_NAME_ARITY_CACHE_ = new();

  private static (string Name, int Arity) GetTypeNameAndArity_(Type expectedType)
    => TYPE_NAME_ARITY_CACHE_.GetOrAdd(
        expectedType,
        static t => {
          var expectedName = t.Name;
          var expectedArity = 0;
          var indexOfBacktick = expectedName.IndexOf('`');
          if (indexOfBacktick != -1) {
            expectedArity = int.Parse(expectedName.Substring(indexOfBacktick + 1));
            expectedName = expectedName.Substring(0, indexOfBacktick);
          }

          return (expectedName, expectedArity);
        });

  public static bool IsSameAs(this ISymbol symbol, ISymbol other)
    => symbol.Name == other.Name &&
       symbol.GetArity() == other.GetArity() &&
       symbol.GetFullyQualifiedNamespace() ==
       other.GetFullyQualifiedNamespace();

  public static bool IsType<T>(this ISymbol symbol)
    => symbol.Name == typeof(T).Name &&
       symbol.GetArity() == typeof(T).GenericTypeArguments.Length &&
       symbol.IsInSameNamespaceAs<T>();

  public static bool IsAttribute<TAttribute>(this ISymbol? symbol)
      where TAttribute : Attribute
    => symbol != null &&
       (symbol.IsType<TAttribute>() ||
        (symbol is INamedTypeSymbol { BaseType: { } baseType } &&
         baseType.IsType<TAttribute>()));

  public static bool IsAttribute(this ISymbol? symbol, Type attributeType)
    => symbol != null &&
       (symbol.IsType(attributeType) ||
        (symbol is INamedTypeSymbol { BaseType: { } baseType } &&
         baseType.IsType(attributeType)));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool IsType(this ISymbol symbol, Type expectedType) {
    var (expectedName, expectedArity) = GetTypeNameAndArity_(expectedType);
    return symbol.Name == expectedName &&
           symbol.GetArity() == expectedArity &&
           symbol.IsInSameNamespaceAs(expectedType);
  }

  public static bool Implements<T>(this ISymbol symbol)
    => symbol.Implements<T>(out _);

  public static bool Implements<T>(this ISymbol symbol,
                                   out INamedTypeSymbol matchingType)
    => symbol.Implements(typeof(T), out matchingType);

  public static bool Implements(this ISymbol symbol, Type type)
    => symbol.Implements(type, out _);

  public static bool Implements(this ITypeSymbol symbol,
                                ITypeSymbol expectedType) {
    var expected = expectedType.WithNullableAnnotation(NullableAnnotation.None);
    var unwrapped = symbol.WithNullableAnnotation(NullableAnnotation.None);
    if (SymbolEqualityComparer.Default.Equals(unwrapped, expected)) {
      return true;
    }

    foreach (var iface in unwrapped.AllInterfaces) {
      if (SymbolEqualityComparer.Default.Equals(
              iface.WithNullableAnnotation(NullableAnnotation.None),
              expected)) {
        return true;
      }
    }

    foreach (var baseType in unwrapped.GetBaseTypes()) {
      if (SymbolEqualityComparer.Default.Equals(
              baseType.WithNullableAnnotation(NullableAnnotation.None),
              expected)) {
        return true;
      }
    }

    return false;
  }

  public static bool Implements(this ISymbol symbol,
                                Type type,
                                out INamedTypeSymbol matchingType) {
    if (symbol is INamedTypeSymbol named && named.IsType(type)) {
      matchingType = named;
      return true;
    }

    if (symbol is ITypeSymbol typeSymbol) {
      foreach (var iface in typeSymbol.AllInterfaces) {
        if (iface.IsType(type)) {
          matchingType = iface;
          return true;
        }
      }

      for (var baseType = typeSymbol.BaseType;
           baseType != null;
           baseType = baseType.BaseType) {
        if (baseType.IsType(type)) {
          matchingType = baseType;
          return true;
        }
      }
    }

    matchingType = default!;
    return false;
  }
}