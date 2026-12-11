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
      INamedTypeSymbol typeSymbol,
      Compilation? compilation = null) {
    if (HasBinarySchemaAttribute_(typeSymbol)) {
      yield break;
    }

    var candidates = new List<(AttributeSyntax Syntax, string AttrName)>();
    var tree = typeDecl.SyntaxTree;
    foreach (var attr in typeSymbol.GetAttributes()) {
      if (IsBinarySchemaOnlyAttribute_(attr.AttributeClass) &&
          attr.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syn &&
          syn.SyntaxTree == tree &&
          typeDecl.AttributeLists.Any(al => al.Span.Contains(syn.Span))) {
        candidates.Add((syn, FormatAttrName_(attr.AttributeClass!)));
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
          candidates.Add((syn, FormatAttrName_(attr.AttributeClass!)));
        }
      }
    }

    if (candidates.Count == 0) {
      yield break;
    }

    if (compilation != null &&
        IsInheritedByBinarySchemaSubtype_(typeSymbol, compilation)) {
      yield break;
    }

    ValidatorManager.EnsureInitialized();
    foreach (var (syn, attrName) in candidates) {
      yield return DiagnosticModel.Create(
          BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE.DiagnosticDescriptor,
          syn.GetLocation(),
          attrName,
          typeSymbol.Name);
    }
  }

  private static bool IsInheritedByBinarySchemaSubtype_(
      INamedTypeSymbol baseSymbol,
      Compilation compilation) {
    foreach (var syntaxTree in compilation.SyntaxTrees) {
      var semanticModel = compilation.GetSemanticModel(syntaxTree);
      foreach (var typeDecl in syntaxTree.GetRoot()
                                         .DescendantNodes()
                                         .OfType<TypeDeclarationSyntax>()) {
        if (typeDecl.BaseList == null || typeDecl.AttributeLists.Count == 0) {
          continue;
        }

        if (semanticModel.GetDeclaredSymbol(typeDecl) is not INamedTypeSymbol candidate ||
            SymbolEqualityComparer.Default.Equals(candidate, baseSymbol) ||
            !HasBinarySchemaAttribute_(candidate)) {
          continue;
        }

        if (InheritsFrom_(candidate, baseSymbol)) {
          return true;
        }
      }
    }

    return false;
  }

  private static bool InheritsFrom_(
      INamedTypeSymbol derived,
      INamedTypeSymbol targetBase) {
    var originalBase = targetBase.OriginalDefinition;
    var current = derived.BaseType;
    while (current != null) {
      if (SymbolEqualityComparer.Default.Equals(current, targetBase) ||
          SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, originalBase)) {
        return true;
      }
      current = current.BaseType;
    }

    return false;
  }

  private static bool HasBinarySchemaAttribute_(INamedTypeSymbol symbol) {
    var fullName = typeof(BinarySchemaAttribute).FullName;
    var bitFieldFullName = typeof(BitFieldAttribute).FullName;
    foreach (var attr in symbol.GetAttributes()) {
      var displayName = attr.AttributeClass?.ToDisplayString();
      if (displayName == fullName ||
          displayName == bitFieldFullName ||
          attr.AttributeClass?.IsType<BinarySchemaAttribute>() == true ||
          attr.AttributeClass?.IsType<BitFieldAttribute>() == true) {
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

