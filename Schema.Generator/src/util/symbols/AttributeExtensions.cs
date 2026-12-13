using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;


namespace schema.util.symbols;

public static class AttributeExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static IEnumerable<AttributeData>
      GetAttributeData<TAttribute>(this ISymbol symbol) {
    var attributeType = typeof(TAttribute);
    return symbol
           .GetAttributes()
           .Where(attributeData
                      => attributeData.AttributeClass?.IsAttribute(
                             attributeType) ??
                         false);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static bool HasAttribute<TAttribute>(this ISymbol symbol)
      where TAttribute : Attribute
    => symbol.GetAttributeData<TAttribute>().Any();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static bool HasAttribute(this ISymbol symbol, Type attributeType) {
    var fullName = attributeType.FullName;
    foreach (var attributeData in symbol.GetAttributes()) {
      var attrClass = attributeData.AttributeClass;
      if (attrClass != null &&
          (attrClass.IsAttribute(attributeType) ||
           attrClass.ToDisplayString() == fullName)) {
        return true;
      }
    }

    return false;
  }
}