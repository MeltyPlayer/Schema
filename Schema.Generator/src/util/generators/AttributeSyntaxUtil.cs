using System;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.symbols;


namespace schema.util.generators;

internal static class AttributeSyntaxUtil {
  private const string ATTRIBUTE_SUFFIX_ = "Attribute";

  public static bool IsPotentialAttributeSyntax<TAttribute>(
      AttributeSyntax syntax) where TAttribute : Attribute {
    var syntaxName = GetUnqualifiedName_(syntax.Name);
    var typeName = typeof(TAttribute).Name;

    if (syntaxName == typeName) {
      return true;
    }

    return typeName.Length == syntaxName.Length + ATTRIBUTE_SUFFIX_.Length &&
           typeName.StartsWith(syntaxName, StringComparison.Ordinal) &&
           typeName.EndsWith(ATTRIBUTE_SUFFIX_, StringComparison.Ordinal);
  }

  public static bool IsExactAttributeType<TAttribute>(
      SemanticModel semanticModel,
      AttributeSyntax syntax) where TAttribute : Attribute
    => semanticModel.GetTypeInfo(syntax).Type?.IsType(typeof(TAttribute)) ==
       true;

  private static string GetUnqualifiedName_(NameSyntax name)
    => name switch {
        SimpleNameSyntax simpleName => simpleName.Identifier.ValueText,
        QualifiedNameSyntax qualifiedName
            => qualifiedName.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        _                              => name.ToString(),
    };
}

