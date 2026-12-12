using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.util.generators;

public readonly record struct ExternalTargetDiagnostic(
    string TargetTypeKey,
    DiagnosticModel Diagnostic,
    bool TargetHasBinarySchema = true);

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

  public abstract TMapped Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache);

  public virtual string GetContainerTypeKey(TMapped mapped) => "";

  public virtual TMapped ApplyExtraDiagnostics(
      TMapped mapped,
      IReadOnlyCollection<DiagnosticModel> diagnostics) => mapped;

  protected virtual IncrementalValueProvider<EquatableArray<ExternalTargetDiagnostic>>?
      CreateGraphDiagnosticsProvider(
          IncrementalGeneratorInitializationContext context) => null;

  protected virtual void InitializeAdditional(
      IncrementalGeneratorInitializationContext context) { }

  public abstract IEnumerable<DiagnosticModel>
      GetDiagnosticsForMappedNamedType(TMapped mapped);

  public abstract IEnumerable<(string fileName, string source)>
      GenerateSourcesForMappedNamedType(TMapped mapped);

  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var attributeFullName = typeof(TAttribute).FullName!;
    var mappedProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
            attributeFullName,
            static (syntaxNode, _) => syntaxNode is TypeDeclarationSyntax,
            (attrContext, _) => {
              if (attrContext.TargetSymbol is not INamedTypeSymbol symbol ||
                  attrContext.TargetNode is not TypeDeclarationSyntax syntax) {
                return default;
              }

              if (!AttributeDeclarationUtil.IsCanonicalAttributeDeclaration(
                      symbol,
                      syntax,
                      attributeFullName)) {
                return default;
              }

              try {
                var symbolCache =
                    new BetterSymbolCache(attrContext.SemanticModel.Compilation);
                var mapped = this.Map(syntax, symbol, symbolCache);
                return new ParseOutcome(mapped, null);
              } catch (Exception ex) {
                return new ParseOutcome(
                    null,
                    DiagnosticModel.ForException(symbol, ex));
              }
            })
        .Where(outcome => outcome.HasValue);

    var resolvedModels = mappedProvider;

    var graphDiagnosticsProvider = this.CreateGraphDiagnosticsProvider(context);
    if (graphDiagnosticsProvider != null) {
      var manualGraphDiagnostics =
          graphDiagnosticsProvider.Value
              .SelectMany((diags, _) =>
                              diags.Where(d => !d.TargetHasBinarySchema)
                                   .Select(d => d.Diagnostic));
      context.RegisterSourceOutput(
          manualGraphDiagnostics,
          static (outputContext, diag) => {
            outputContext.ReportDiagnostic(diag.ToDiagnostic());
          });

      resolvedModels =
          resolvedModels
              .Combine(graphDiagnosticsProvider.Value)
              .Select((pair, _) => {
                var (outcome, graphDiags) = pair;
                if (outcome.Model is not { } model || graphDiags.IsEmpty) {
                  return outcome;
                }

                var containerKey = this.GetContainerTypeKey(model);
                List<DiagnosticModel>? matchingDiagnostics = null;
                foreach (var diag in graphDiags) {
                  if (diag.TargetHasBinarySchema &&
                      diag.TargetTypeKey == containerKey) {
                    matchingDiagnostics ??= [];
                    matchingDiagnostics.Add(diag.Diagnostic);
                  }
                }

                if (matchingDiagnostics == null) {
                  return outcome;
                }

                return outcome with {
                    Model = this.ApplyExtraDiagnostics(model, matchingDiagnostics)
                };
              });
    }

    context.RegisterSourceOutput(
        resolvedModels,
        (outputContext, outcome) => {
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
        });

    this.InitializeAdditional(context);
  }
}
