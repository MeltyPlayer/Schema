using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.symbols;

namespace schema.util.generators;

internal static class AttributeDeclarationUtil {
  public static bool IsCanonicalAttributeDeclaration(
      INamedTypeSymbol symbol,
      TypeDeclarationSyntax syntax,
      string attributeFullName) {
    var firstAttrRef = symbol.GetAttributes()
                             .FirstOrDefault(a =>
                                 a.AttributeClass is { } cls &&
                                 (cls.ToDisplayString() == attributeFullName ||
                                  $"{cls.GetFullyQualifiedNamespace()}.{cls.MetadataName}" ==
                                  attributeFullName))
                             ?.ApplicationSyntaxReference;
    if (firstAttrRef == null) {
      return true;
    }

    return firstAttrRef.SyntaxTree == syntax.SyntaxTree &&
           syntax.Span.Contains(firstAttrRef.Span);
  }

  public static bool IsCanonicalTypeDeclaration(
      INamedTypeSymbol symbol,
      TypeDeclarationSyntax syntax,
      Func<TypeDeclarationSyntax, bool>? isPreferredSyntax = null) {
    SyntaxReference? fallbackRef = null;
    foreach (var syntaxRef in symbol.DeclaringSyntaxReferences) {
      fallbackRef ??= syntaxRef;
      if (isPreferredSyntax != null &&
          syntaxRef.GetSyntax() is TypeDeclarationSyntax candidate &&
          isPreferredSyntax(candidate)) {
        return syntaxRef.SyntaxTree == syntax.SyntaxTree &&
               syntaxRef.Span == syntax.Span;
      }
    }

    return fallbackRef != null &&
           fallbackRef.SyntaxTree == syntax.SyntaxTree &&
           fallbackRef.Span == syntax.Span;
  }
}

