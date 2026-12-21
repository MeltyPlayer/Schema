using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.util.generators;

public abstract class BMappedNamedTypesWithAttributeGenerator<
    TAttribute, TMapped>
    : IIncrementalGenerator
    where TAttribute : Attribute
    where TMapped : class {
  private readonly record struct ParseOutcome(
      TMapped? Model,
      DiagnosticModel? ExceptionDiagnostic) {
    public bool HasValue => this.Model is not null ||
                            this.ExceptionDiagnostic is not null;
  }

  public virtual TMapped Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache)
    => throw new NotSupportedException();

  protected virtual bool FilterNamedTypesBeforeGenerating(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol)
    => true;

  protected virtual TMapped Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel,
      BetterSymbolCache symbolCache)
    => this.Map(syntax, typeSymbol, symbolCache);

  protected virtual (
      IncrementalValueProvider<EquatableArray<DiagnosticModel>>? Diagnostics,
      IncrementalValueProvider<EquatableArray<string>>? GenerationContext)
      CreateGraphProviders(
          IncrementalGeneratorInitializationContext context)
    => (null, null);

  protected virtual bool IsGenerationContextIndependent(TMapped mapped)
    => true;

  protected virtual TMapped ApplyGenerationContext(
      TMapped mapped,
      EquatableArray<string> generationContext)
    => mapped;

  protected virtual string[] AdditionalAttributeMetadataNames => [];

  protected virtual void InitializeAdditional(
      IncrementalGeneratorInitializationContext context) { }

  public abstract IEnumerable<DiagnosticModel>
      GetDiagnosticsForMappedNamedType(TMapped mapped);

  public abstract IEnumerable<(string fileName, string source)>
      GenerateSourcesForMappedNamedType(TMapped mapped);

  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var attributeFullName = typeof(TAttribute).FullName!;
    var (graphDiagnosticsProvider, genContextProvider) =
        this.CreateGraphProviders(context);
    if (graphDiagnosticsProvider != null) {
      var graphDiagnostics =
          graphDiagnosticsProvider.Value.SelectMany((diags, _) => diags);
      context.RegisterSourceOutput(
          graphDiagnostics,
          static (outputContext, diag) => {
            outputContext.ReportDiagnostic(diag.ToDiagnostic());
          });
    }

    this.RegisterAttributeProvider_(
        context,
        attributeFullName,
        genContextProvider);
    foreach (var extraMetadataName in this.AdditionalAttributeMetadataNames) {
      this.RegisterAttributeProvider_(
          context,
          extraMetadataName,
          genContextProvider);
    }

    this.InitializeAdditional(context);
  }

  private void RegisterAttributeProvider_(
      IncrementalGeneratorInitializationContext context,
      string attributeMetadataName,
      IncrementalValueProvider<EquatableArray<string>>? genContextProvider) {
    var mappedProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
            attributeMetadataName,
            static (syntaxNode, _) => syntaxNode is TypeDeclarationSyntax,
            (attrContext, _) => {
              if (attrContext.TargetSymbol is not INamedTypeSymbol symbol ||
                  attrContext.TargetNode is not TypeDeclarationSyntax syntax) {
                return default;
              }

              if (!AttributeDeclarationUtil.IsCanonicalAttributeDeclaration(
                      symbol,
                      syntax,
                      attributeMetadataName)) {
                return default;
              }

              if (!this.FilterNamedTypesBeforeGenerating(syntax, symbol)) {
                return default;
              }

              try {
                var symbolCache =
                    BetterSymbolCache.GetOrCreate(
                        attrContext.SemanticModel.Compilation);
                var mapped = this.Map(
                    syntax,
                    symbol,
                    attrContext.SemanticModel,
                    symbolCache);
                return new ParseOutcome(mapped, null);
              } catch (Exception ex) {
                return new ParseOutcome(
                    null,
                    DiagnosticModel.ForException(symbol, ex));
              }
            })
        .Where(outcome => outcome.HasValue);

    if (genContextProvider != null) {
      var independentOutcomes = mappedProvider.Where(
          outcome => outcome.Model is null ||
                     this.IsGenerationContextIndependent(outcome.Model));
      var dependentOutcomes =
          mappedProvider
              .Where(
                  outcome => outcome.Model is not null &&
                             !this.IsGenerationContextIndependent(outcome.Model))
              .Combine(genContextProvider.Value)
              .Select(
                  (pair, _) => new ParseOutcome(
                      this.ApplyGenerationContext(
                          pair.Left.Model!,
                          pair.Right),
                      null));

      context.RegisterSourceOutput(
          independentOutcomes,
          (outputContext, outcome) => this.EmitOutcome_(outputContext, outcome));
      context.RegisterSourceOutput(
          dependentOutcomes,
          (outputContext, outcome) => this.EmitOutcome_(outputContext, outcome));
    } else {
      context.RegisterSourceOutput(
          mappedProvider,
          (outputContext, outcome) => this.EmitOutcome_(outputContext, outcome));
    }
  }

  private void EmitOutcome_(
      SourceProductionContext outputContext,
      ParseOutcome outcome) {
    if (outcome.ExceptionDiagnostic is { } exceptionDiagnostic) {
      outputContext.ReportDiagnostic(exceptionDiagnostic.ToDiagnostic());
      return;
    }

    if (outcome.Model is not { } model) {
      return;
    }

    try {
      foreach (var diagnosticModel in
               this.GetDiagnosticsForMappedNamedType(model)) {
        outputContext.ReportDiagnostic(diagnosticModel.ToDiagnostic());
      }

      foreach (var (fileName, source) in
               this.GenerateSourcesForMappedNamedType(model)) {
        outputContext.AddSource(fileName, source);
      }
    } catch (Exception ex) {
      outputContext.ReportDiagnostic(
          Rules.CreateExceptionDiagnostic(ex));
    }
  }
}
