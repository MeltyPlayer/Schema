using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace schema.util.generators;

internal static class AttributeDeclarationUtil {
  public static bool IsCanonicalAttributeDeclaration(
      INamedTypeSymbol symbol,
      TypeDeclarationSyntax syntax,
      string attributeFullName) {
    var firstAttrRef = symbol.GetAttributes()
                             .FirstOrDefault(a =>
                                 a.AttributeClass?.ToDisplayString() ==
                                 attributeFullName)
                             ?.ApplicationSyntaxReference;
    if (firstAttrRef == null) {
      return true;
    }

    return firstAttrRef.SyntaxTree == syntax.SyntaxTree &&
           syntax.Span.Contains(firstAttrRef.Span);
  }
}

