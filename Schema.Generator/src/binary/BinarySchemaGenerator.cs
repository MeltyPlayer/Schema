using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.binary.codegen;
using schema.binary.validators;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary;

[Generator(LanguageNames.CSharp)]
public class BinarySchemaGenerator
    : BMappedNamedTypesWithAttributeGenerator<BinarySchemaAttribute,
        IBinarySchemaContainer> {
  private readonly BinarySchemaContainerParser parser_ = new();

  private readonly BinarySchemaFileGenerator fileImpl_ = new();

  public override IBinarySchemaContainer Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache) {
    IBinarySchemaContainer mapped;
    try {
      mapped = symbolCache.GetOrParseContainer(typeSymbol, this.parser_);
    } catch (Exception e) {
      var betterSymbol = symbolCache.FromType(typeSymbol);
      betterSymbol.ReportException(e);
      return this.parser_.StubContainer(betterSymbol);
    }

    // If there's any errors, it's safest to just not generate anything.
    if (mapped.DiagnosticModels.Count > 0) {
      return this.parser_.StubContainer(typeSymbol, mapped.DiagnosticModels);
    }

    return mapped;
  }

  protected override (
      IncrementalValueProvider<EquatableArray<DiagnosticModel>>? Diagnostics,
      IncrementalValueProvider<EquatableArray<string>>? GenerationContext)
      CreateGraphProviders(
          IncrementalGeneratorInitializationContext context) {
    var nodesPerDecl =
        context.SyntaxProvider.CreateSyntaxProvider(
                   static (node, _) =>
                       node is TypeDeclarationSyntax tds &&
                       SchemaTypeGraphExtractor.HasRelevantDeclarationSyntax(tds),
                   static (ctx, _) => {
                     if (ctx.Node is not TypeDeclarationSyntax typeDecl ||
                         ctx.SemanticModel.GetDeclaredSymbol(typeDecl) is not INamedTypeSymbol symbol) {
                       return default;
                     }

                     return GraphValidator
                         .ExtractFromTypeDeclaration(
                             typeDecl,
                             symbol,
                             ctx.SemanticModel)
                         .ToEquatableArray();
                   })
               .Where(arr => !arr.IsEmpty);

    var allNodes =
        nodesPerDecl
            .Collect()
            .Select(static (batches, _) =>
                        batches.SelectMany(b => b)
                               .ToEquatableArray());

    var diags = allNodes.Select(
        static (nodes, _) =>
            GraphValidator
                .Validate(nodes)
                .Select(d => d.Diagnostic)
                .ToEquatableArray());

    var trackingSummariesPerDecl =
        nodesPerDecl
            .Select(static (nodes, _) =>
                        GraphValidator.ExtractTrackingSummaries(
                            nodes.AsImmutableArray()))
            .Where(static s => !s.IsEmpty);

    var trackedTypeKeys =
        trackingSummariesPerDecl
            .Collect()
            .Select(static (batches, _) =>
                        GraphValidator.GetScopeTrackedTypeKeys(batches));

    return (diags, trackedTypeKeys);
  }

  protected override bool IsGenerationContextIndependent(
      IBinarySchemaContainer mapped)
    => !mapped.NeedsRead && !mapped.NeedsWrite;

  protected override IBinarySchemaContainer ApplyGenerationContext(
      IBinarySchemaContainer mapped,
      EquatableArray<string> generationContext) {
    var isSoaTarget =
        mapped.IsStructOfArraysTarget ||
        (!generationContext.IsEmpty &&
         generationContext.Contains("soa:" + mapped.Type.FullTypeKey));
    var updated = mapped.WithStructOfArraysTarget(isSoaTarget);

    if (!updated.NeedsWrite) {
      return updated;
    }

    var prefix = updated.Type.FullTypeKey + "#";
    var extElemList = default(System.Collections.Generic.List<string>);
    for (var i = 0; i < generationContext.Count; ++i) {
      var entry = generationContext[i];
      if (entry.StartsWith(prefix, System.StringComparison.Ordinal)) {
        (extElemList ??= []).Add(entry.Substring(prefix.Length));
      }
    }

    var extElemArr = extElemList != null
        ? extElemList.ToEquatableArray()
        : EquatableArray<string>.Empty;
    var hasExtTracking =
        !updated.HasTrackMemberScopesAttribute &&
        !generationContext.IsEmpty &&
        generationContext.Contains(updated.Type.FullTypeKey);

    return updated.WithExternalMemberTracking(hasExtTracking, extElemArr);
  }

  protected override void InitializeAdditional(
      IncrementalGeneratorInitializationContext context) {
    var binarySchemaBaseKeys =
        context.SyntaxProvider.ForAttributeWithMetadataName(
                   typeof(BinarySchemaAttribute).FullName!,
                   static (node, _) => node is TypeDeclarationSyntax,
                   static (attrCtx, _) => {
                     if (attrCtx.TargetSymbol is not INamedTypeSymbol symbol) {
                       return default(EquatableArray<string>);
                     }

                     return OrphanBinaryAttributeValidator
                         .CollectBaseTypeKeys(symbol)
                         .ToEquatableArray();
                   })
               .Where(keys => !keys.IsEmpty)
               .Collect()
               .Select(static (batches, _) =>
                           batches.SelectMany(b => b)
                                  .Distinct(StringComparer.Ordinal)
                                  .OrderBy(k => k, StringComparer.Ordinal)
                                  .ToEquatableArray());

    var orphanCandidates =
        context.SyntaxProvider.CreateSyntaxProvider(
                   static (node, _) =>
                       node is TypeDeclarationSyntax tds &&
                       OrphanBinaryAttributeValidator.HasCandidateAttributeSyntax(tds),
                   static (ctx, _) => {
                     if (ctx.Node is not TypeDeclarationSyntax typeDecl ||
                         ctx.SemanticModel.GetDeclaredSymbol(typeDecl) is not INamedTypeSymbol symbol) {
                       return default(OrphanAttributeCandidateSet);
                     }

                     return OrphanBinaryAttributeValidator.ExtractCandidates(
                         typeDecl,
                         symbol);
                   })
               .Where(static candidate => !candidate.IsEmpty);

    var orphanDiagnostics =
        orphanCandidates
            .Combine(binarySchemaBaseKeys)
            .SelectMany(static (pair, _) => {
              var (candidate, baseKeys) = pair;
              if (!candidate.IsBitField &&
                  baseKeys.Contains(candidate.TypeKey, StringComparer.Ordinal)) {
                return candidate.AlwaysReportedDiagnostics;
              }

              return candidate.AlwaysReportedDiagnostics
                              .Concat(candidate.InheritableDiagnostics)
                              .ToEquatableArray();
            });

    context.RegisterSourceOutput(
        orphanDiagnostics,
        static (outputContext, diag) => {
          outputContext.ReportDiagnostic(diag.ToDiagnostic());
        });
  }

  public override IEnumerable<DiagnosticModel>
      GetDiagnosticsForMappedNamedType(IBinarySchemaContainer container)
    => container.DiagnosticModels;

  public override IEnumerable<(string fileName, string source)>
      GenerateSourcesForMappedNamedType(IBinarySchemaContainer container) {
    if (!container.NeedsRead &&
        !container.NeedsWrite &&
        container.Chunks?.ImplementsIChunks != true) {
      yield break;
    }

    yield return ($"{container.Type.UniqueGeneratorName}.g",
                  this.fileImpl_.Generate(container));
  }
}