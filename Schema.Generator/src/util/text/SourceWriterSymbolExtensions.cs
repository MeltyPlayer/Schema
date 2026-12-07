using System;

using Microsoft.CodeAnalysis;

using schema.util.generators;
using schema.util.symbols;


namespace schema.util.text;

public static class SourceWriterSymbolExtensions {
  public static void WriteNamespaceAndParentTypeBlocks(
      this ISourceWriter sw,
      INamedTypeSymbol symbol,
      Action insideBlockHandler) {
    var fullyQualifiedNamespace = symbol.GetNamespaceBlockLabel();
    if (fullyQualifiedNamespace != null) {
      sw.WriteLine($"namespace {fullyQualifiedNamespace};")
        .WriteLine();
    }

    var declaringTypes = symbol.GetDeclaringTypesDownward();
    foreach (var declaringType in declaringTypes) {
      sw.EnterBlock(declaringType
                        .GetQualifiersAndNameAndGenericParametersFor());
    }

    insideBlockHandler();

    // parent types
    foreach (var _ in declaringTypes) {
      sw.ExitBlock();
    }
  }

  public static void WriteNamespaceAndParentTypeBlocks(
      this ISourceWriter sw,
      TypeDeclarationModel type,
      Action insideBlockHandler) {
    if (type.NamespaceBlockLabel != null) {
      sw.WriteLine($"namespace {type.NamespaceBlockLabel};")
        .WriteLine();
    }

    foreach (var declaringTypeHeader in type.ContainingTypeHeaders) {
      sw.EnterBlock(declaringTypeHeader);
    }

    insideBlockHandler();

    foreach (var _ in type.ContainingTypeHeaders) {
      sw.ExitBlock();
    }
  }
}