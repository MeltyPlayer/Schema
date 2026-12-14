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
      where TAttribute : Attribute {
    var attributeType = typeof(TAttribute);
    foreach (var attributeData in symbol.GetAttributes()) {
      if (attributeData.AttributeClass?.IsAttribute(attributeType) == true) {
        return true;
      }
    }

    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static bool HasAttribute(this ISymbol symbol, Type attributeType) {
    var fullName = attributeType.FullName;
    var shortName = attributeType.Name;
    var btIdx = shortName.IndexOf('`');
    if (btIdx >= 0) {
      shortName = shortName.Substring(0, btIdx);
    }

    foreach (var attributeData in symbol.GetAttributes()) {
      var attrClass = attributeData.AttributeClass;
      if (attrClass != null &&
          (attrClass.IsAttribute(attributeType) ||
           (attrClass.Name == shortName &&
            attrClass.ToDisplayString() == fullName))) {
        return true;
      }
    }

    return false;
  }
}