using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.binary.parser;

namespace schema.binary;

public static class BinarySchemaContainerExtensions {
  public static bool IsRecursive(this INamedTypeSymbol containerTypeSymbol) {
    var checkedTypeSymbols = new HashSet<ITypeSymbol>(
        SymbolEqualityComparer.Default);
    var typeInfoParser = TypeInfoParser.Instance;

    var containerQueue = new Queue<INamedTypeSymbol>();
    containerQueue.Enqueue(containerTypeSymbol);

    while (containerQueue.Count > 0) {
      var currentContainer = containerQueue.Dequeue();
      foreach (var (_, _, _, memberTypeInfo) in
               typeInfoParser.ParseMembers(currentContainer)) {
        if (memberTypeInfo == null) {
          continue;
        }

        var typeSymbol = memberTypeInfo.TypeSymbol;
        if (!checkedTypeSymbols.Add(typeSymbol)) {
          continue;
        }

        if (SymbolEqualityComparer.Default.Equals(
                typeSymbol,
                containerTypeSymbol)) {
          return true;
        }

        if (memberTypeInfo is ISequenceTypeInfo sequenceTypeInfo) {
          var elementType = sequenceTypeInfo.ElementTypeInfo.TypeSymbol;
          if (SymbolEqualityComparer.Default.Equals(
                  elementType,
                  containerTypeSymbol)) {
            return true;
          }

          if (checkedTypeSymbols.Add(elementType) &&
              sequenceTypeInfo.ElementTypeInfo is IContainerTypeInfo &&
              !MemberReferenceUtil.IsKnownStruct(elementType, out _) &&
              elementType is INamedTypeSymbol elemNamedTypeSymbol) {
            containerQueue.Enqueue(elemNamedTypeSymbol);
          }
        }

        if (memberTypeInfo is IContainerTypeInfo &&
            !MemberReferenceUtil.IsKnownStruct(typeSymbol, out _) &&
            typeSymbol is INamedTypeSymbol childNamedTypeSymbol) {
          containerQueue.Enqueue(childNamedTypeSymbol);
        }
      }
    }

    return false;
  }
}