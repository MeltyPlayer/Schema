using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.diagnostics;


namespace schema.util.generators;

public abstract class BNamedTypesWithAttributeGenerator<TAttribute, TModel>
    : IIncrementalGenerator
    where TAttribute : Attribute
    where TModel : class, IEquatable<TModel> {
  private readonly record struct ParseOutcome(
      TModel? Model,
      DiagnosticModel? ExceptionDiagnostic) {
    public bool HasValue => this.Model is not null ||
                            this.ExceptionDiagnostic is not null;
  }

  internal virtual bool FilterNamedTypesBeforeGenerating(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol symbol) => true;

  internal abstract TModel ParseModel(
      INamedTypeSymbol symbol,
      SemanticModel semanticModel,
      TypeDeclarationSyntax syntax);

  internal abstract IEnumerable<(string fileName, string source)>
      GenerateSourcesForModel(TModel model);

  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var attributeFullName = typeof(TAttribute).FullName!;
    var modelProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
            attributeFullName,
            static (syntaxNode, _) => syntaxNode is TypeDeclarationSyntax,
            (attrContext, _) => {
              if (attrContext.TargetSymbol is not INamedTypeSymbol symbol ||
                  attrContext.TargetNode is not TypeDeclarationSyntax syntax) {
                return default;
              }

              // For split partial types carrying [TAttribute] on multiple parts,
              // only emit from the canonical first declaration holding the attribute.
              if (!IsCanonicalAttributeDeclaration_(
                      symbol,
                      syntax,
                      attributeFullName)) {
                return default;
              }

              if (!this.FilterNamedTypesBeforeGenerating(syntax, symbol)) {
                return default;
              }

              try {
                var model = this.ParseModel(
                    symbol,
                    attrContext.SemanticModel,
                    syntax);
                return new ParseOutcome(model, null);
              } catch (Exception e) {
                return new ParseOutcome(
                    null,
                    DiagnosticModel.ForException(symbol, e));
              }
            })
        .Where(outcome => outcome.HasValue);

    context.RegisterSourceOutput(
        modelProvider,
        (outputContext, outcome) => {
          if (outcome.ExceptionDiagnostic is { } diagnosticModel) {
            outputContext.ReportDiagnostic(diagnosticModel.ToDiagnostic());
            return;
          }

          if (outcome.Model is { } model) {
            foreach (var (fileName, source) in
                     this.GenerateSourcesForModel(model)) {
              outputContext.AddSource(fileName, source);
            }
          }
        });
  }

  private static bool IsCanonicalAttributeDeclaration_(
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