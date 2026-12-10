using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class OrphanBinaryAttributeValidator : IValidator {
  private static readonly string ABSTRACTIONS_ASSEMBLY_NAME_ =
      typeof(BinarySchemaAttribute).Assembly.GetName().Name;

  public static readonly Rule BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
      = new(
          "BinarySchema attribute used without [BinarySchema]",
          "Attribute '[{0}]' is used on '{1}', which is not a [BinarySchema] type. Add [BinarySchema] to '{1}' or remove the attribute.");

  public static IEnumerable<DiagnosticModel> GetDiagnostics(
      TypeDeclarationSyntax typeDecl,
      INamedTypeSymbol typeSymbol) {
    if (HasBinarySchemaAttribute_(typeSymbol)) {
      yield break;
    }

    var tree = typeDecl.SyntaxTree;
    foreach (var attr in typeSymbol.GetAttributes()) {
      if (IsBinarySchemaOnlyAttribute_(attr.AttributeClass) &&
          attr.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syn &&
          syn.SyntaxTree == tree &&
          typeDecl.AttributeLists.Any(al => al.Span.Contains(syn.Span))) {
        yield return DiagnosticModel.Create(
            BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE.DiagnosticDescriptor,
            syn.GetLocation(),
            FormatAttrName_(attr.AttributeClass!),
            typeSymbol.Name);
      }
    }

    foreach (var member in typeSymbol.GetMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol or IMethodSymbol)) {
        continue;
      }

      foreach (var attr in member.GetAttributes()) {
        if (IsBinarySchemaOnlyAttribute_(attr.AttributeClass) &&
            attr.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syn &&
            syn.SyntaxTree == tree &&
            typeDecl.Span.Contains(syn.Span)) {
          yield return DiagnosticModel.Create(
              BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE.DiagnosticDescriptor,
              syn.GetLocation(),
              FormatAttrName_(attr.AttributeClass!),
              typeSymbol.Name);
        }
      }
    }
  }

  private static bool HasBinarySchemaAttribute_(INamedTypeSymbol symbol) {
    var fullName = typeof(BinarySchemaAttribute).FullName;
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() == fullName ||
          attr.AttributeClass?.IsType<BinarySchemaAttribute>() == true) {
        return true;
      }
    }

    return false;
  }

  private static bool IsBinarySchemaOnlyAttribute_(INamedTypeSymbol? attrClass)
    => attrClass?.ContainingAssembly?.Name == ABSTRACTIONS_ASSEMBLY_NAME_ &&
       attrClass.GetFullyQualifiedNamespace()
                .StartsWith("schema.binary.attributes");

  private static string FormatAttrName_(INamedTypeSymbol attrClass) {
    var name = attrClass.Name;
    return name.EndsWith("Attribute")
        ? name.Substring(0, name.Length - "Attribute".Length)
        : name;
  }
}

