using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.util.generators;

public readonly record struct ExternalTargetDependency(
    string ContainerTypeKey,
    string MemberName);

public readonly record struct ExternalTargetDiagnostic(
    string TargetTypeKey,
    DiagnosticModel Diagnostic);

public abstract class BMappedNamedTypesWithAttributeGenerator<
    TAttribute, TMapped>
    : IIncrementalGenerator
    where TAttribute : Attribute
    where TMapped : class {
  private readonly record struct ParseOutcome(
      TMapped? Model,
      EquatableArray<ExternalTargetDependency> ExternalTargets,
      DiagnosticModel? ExceptionDiagnostic) {
    public bool HasValue => this.Model is not null ||
                            this.ExceptionDiagnostic is not null;
  }

  public abstract TMapped Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache);

  public virtual IEnumerable<ExternalTargetDependency> GetExternalDependencies(
      TMapped mapped) => [];

  public virtual string GetContainerTypeKey(TMapped mapped) => "";

  public virtual TMapped ApplyExternalDependencies(
      TMapped mapped,
      IReadOnlyCollection<string> trackedMemberNames) => mapped;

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
                var externalTargets =
                    this.GetExternalDependencies(mapped)
                        .Distinct()
                        .OrderBy(t => t.ContainerTypeKey, StringComparer.Ordinal)
                        .ThenBy(t => t.MemberName, StringComparer.Ordinal)
                        .ToEquatableArray();
                return new ParseOutcome(mapped, externalTargets, null);
              } catch (Exception ex) {
                return new ParseOutcome(
                    null,
                    EquatableArray<ExternalTargetDependency>.Empty,
                    DiagnosticModel.ForException(symbol, ex));
              }
            })
        .Where(outcome => outcome.HasValue);

    var allExternalTargets =
        mappedProvider
            .SelectMany((outcome, _) => outcome.ExternalTargets.AsImmutableArray())
            .Collect()
            .Select((items, _) =>
                        items.Distinct()
                             .OrderBy(x => x.ContainerTypeKey,
                                      StringComparer.Ordinal)
                             .ThenBy(x => x.MemberName,
                                     StringComparer.Ordinal)
                             .ToEquatableArray());

    var resolvedModels =
        mappedProvider
            .Combine(allExternalTargets)
            .Select((pair, _) => {
              var (outcome, targets) = pair;
              if (outcome.Model is not { } model) {
                return outcome;
              }

              if (targets.IsEmpty) {
                return outcome with {
                    ExternalTargets =
                    EquatableArray<ExternalTargetDependency>.Empty,
                };
              }

              var containerKey = this.GetContainerTypeKey(model);
              List<string>? matchingMemberNames = null;
              foreach (var target in targets) {
                if (target.ContainerTypeKey == containerKey) {
                  matchingMemberNames ??= [];
                  matchingMemberNames.Add(target.MemberName);
                }
              }

              var updatedModel = matchingMemberNames != null
                  ? this.ApplyExternalDependencies(model, matchingMemberNames)
                  : model;
              return new ParseOutcome(
                  updatedModel,
                  EquatableArray<ExternalTargetDependency>.Empty,
                  outcome.ExceptionDiagnostic);
            });

    var graphDiagnosticsProvider = this.CreateGraphDiagnosticsProvider(context);
    if (graphDiagnosticsProvider != null) {
      var allContainerKeys =
          resolvedModels
              .Select((outcome, _) => outcome.Model is { } m
                          ? this.GetContainerTypeKey(m)
                          : "")
              .Where(k => !string.IsNullOrEmpty(k))
              .Collect()
              .Select((keys, _) =>
                          keys.Distinct(StringComparer.Ordinal)
                              .OrderBy(k => k, StringComparer.Ordinal)
                              .ToEquatableArray());

      resolvedModels =
          resolvedModels
              .Combine(graphDiagnosticsProvider.Value)
              .Combine(allContainerKeys)
              .Select((triple, _) => {
                var ((outcome, graphDiags), containerKeys) = triple;
                if (outcome.Model is not { } model || graphDiags.IsEmpty) {
                  return outcome;
                }

                var containerKey = this.GetContainerTypeKey(model);
                var keySet = new HashSet<string>(containerKeys, StringComparer.Ordinal);
                var firstKey = containerKeys.Count > 0 ? containerKeys[0] : "";
                List<DiagnosticModel>? matchingDiagnostics = null;
                foreach (var diag in graphDiags) {
                  var isDirectMatch = diag.TargetTypeKey == containerKey;
                  var isManualFallback =
                      !keySet.Contains(diag.TargetTypeKey) &&
                      containerKey == firstKey;
                  if (isDirectMatch || isManualFallback) {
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
