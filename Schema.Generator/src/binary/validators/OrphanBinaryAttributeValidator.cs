using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.validators;

public readonly record struct OrphanAttributeCandidateSet(
    string TypeKey,
    bool IsBitField,
    EquatableArray<DiagnosticModel> Diagnostics) {
  public bool IsEmpty => this.Diagnostics.IsEmpty;
}

public sealed class OrphanBinaryAttributeValidator : IValidator {
  private static readonly string ABSTRACTIONS_ASSEMBLY_NAME_ =
      typeof(BinarySchemaAttribute).Assembly.GetName().Name;

  public static readonly Rule BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
      = new(
          "BinarySchema attribute used without [BinarySchema]",
          "Attribute '[{0}]' is used on '{1}', which is not a [BinarySchema] type. Add [BinarySchema] to '{1}' or remove the attribute.");

  public static bool HasCandidateAttributeSyntax(TypeDeclarationSyntax tds) {
    if (tds.AttributeLists.Count > 0) {
      return true;
    }

    foreach (var member in tds.Members) {
      if (member.AttributeLists.Count > 0) {
        return true;
      }
    }

    return false;
  }

  public static IEnumerable<string> CollectBaseTypeKeys(INamedTypeSymbol symbol) {
    var current = symbol.BaseType;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      yield return GetTypeKey_(current);
      if (current.IsGenericType) {
        yield return GetTypeKey_(current.OriginalDefinition);
      }
      current = current.BaseType;
    }
  }

  public static OrphanAttributeCandidateSet ExtractCandidates(
      TypeDeclarationSyntax typeDecl,
      INamedTypeSymbol typeSymbol) {
    if (HasBinarySchemaAttribute_(typeSymbol)) {
      return default;
    }

    var isBitField = HasBitFieldAttribute_(typeSymbol);
    if (!isBitField && typeSymbol.IsAbstractClass()) {
      return default;
    }

    var candidates = new List<(AttributeSyntax Syntax, string AttrName, INamedTypeSymbol AttrClass, string TargetName)>();
    var tree = typeDecl.SyntaxTree;
    foreach (var attr in typeSymbol.GetAttributes()) {
      if (attr.AttributeClass is { } attrClass &&
          IsBinarySchemaOnlyAttribute_(attrClass) &&
          (!isBitField || !IsAllowedOnBitFieldType_(attrClass)) &&
          attr.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syn &&
          syn.SyntaxTree == tree &&
          typeDecl.AttributeLists.Any(al => al.Span.Contains(syn.Span))) {
        candidates.Add((syn, FormatAttrName_(attrClass), attrClass, typeSymbol.Name));
      }
    }

    foreach (var member in typeSymbol.GetMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol or IMethodSymbol)) {
        continue;
      }

      foreach (var attr in member.GetAttributes()) {
        if (attr.AttributeClass is { } attrClass &&
            IsBinarySchemaOnlyAttribute_(attrClass) &&
            (!isBitField || !IsAllowedOnBitFieldMember_(attrClass)) &&
            attr.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syn &&
            syn.SyntaxTree == tree &&
            typeDecl.Span.Contains(syn.Span)) {
          candidates.Add((syn, FormatAttrName_(attrClass), attrClass, member.Name));
        }
      }
    }

    if (candidates.Count == 0) {
      return default;
    }

    ValidatorManager.EnsureInitialized();
    var diagnostics = new DiagnosticModel[candidates.Count];
    for (var i = 0; i < candidates.Count; ++i) {
      var (syn, attrName, attrClass, targetName) = candidates[i];
      diagnostics[i] = IsBitFieldOnlyAttribute_(attrClass)
          ? DiagnosticModel.Create(
              BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor,
              syn.GetLocation(),
              targetName)
          : DiagnosticModel.Create(
              BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE.DiagnosticDescriptor,
              syn.GetLocation(),
              attrName,
              typeSymbol.Name);
    }

    return new OrphanAttributeCandidateSet(
        GetTypeKey_(typeSymbol),
        isBitField,
        diagnostics.ToEquatableArray());
  }

  public static IEnumerable<DiagnosticModel> GetDiagnostics(
      TypeDeclarationSyntax typeDecl,
      INamedTypeSymbol typeSymbol,
      Compilation? compilation = null) {
    var candidateSet = ExtractCandidates(typeDecl, typeSymbol);
    if (candidateSet.IsEmpty) {
      return [];
    }

    if (!candidateSet.IsBitField &&
        compilation != null &&
        IsInheritedByBinarySchemaSubtype_(typeSymbol, compilation)) {
      return [];
    }

    return candidateSet.Diagnostics;
  }

  private static string GetTypeKey_(INamedTypeSymbol symbol)
    => symbol.WithNullableAnnotation(NullableAnnotation.None)
             .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

  private static bool IsInheritedByBinarySchemaSubtype_(
      INamedTypeSymbol baseSymbol,
      Compilation compilation) {
    foreach (var syntaxTree in compilation.SyntaxTrees) {
      var semanticModel = compilation.GetSemanticModel(syntaxTree);
      foreach (var typeDecl in syntaxTree.GetRoot()
                                         .DescendantNodes()
                                         .OfType<TypeDeclarationSyntax>()) {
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
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() == fullName ||
          attr.AttributeClass?.IsType<BinarySchemaAttribute>() == true) {
        return true;
      }
    }

    return false;
  }

  private static bool HasBitFieldAttribute_(INamedTypeSymbol symbol) {
    var fullName = typeof(BitFieldAttribute).FullName;
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() == fullName ||
          attr.AttributeClass?.IsType<BitFieldAttribute>() == true) {
        return true;
      }
    }

    return false;
  }

  private static bool IsBitFieldOnlyAttribute_(INamedTypeSymbol attrClass)
    => attrClass.IsType<BitsAttribute>() || attrClass.IsType<PadBitsAttribute>();

  private static bool IsAllowedOnBitFieldType_(INamedTypeSymbol attrClass)
    => attrClass.IsType<BitFieldAttribute>() ||
       attrClass.IsType<EndiannessAttribute>();

  private static bool IsAllowedOnBitFieldMember_(INamedTypeSymbol attrClass)
    => IsBitFieldOnlyAttribute_(attrClass) ||
       attrClass.IsType<IgnoreAttribute>();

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

