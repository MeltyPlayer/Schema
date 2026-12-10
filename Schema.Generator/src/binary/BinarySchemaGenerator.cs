using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.binary.text;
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

  private readonly BinarySchemaOffsetsGenerator offsetsImpl_ = new();
  private readonly BinarySchemaReaderGenerator readerImpl_ = new();
  private readonly BinarySchemaWriterGenerator writerImpl_ = new();

  public override IBinarySchemaContainer Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache) {
    var betterSymbol = symbolCache.FromType(typeSymbol);
    IBinarySchemaContainer mapped;
    try {
      mapped = this.parser_.ParseContainer(betterSymbol);
    } catch (Exception e) {
      betterSymbol.ReportException(e);
      mapped = this.parser_.StubContainer(betterSymbol);
    }

    // If there's any errors, it's safest to just not generate anything.
    if (betterSymbol.DiagnosticModels.Count > 0) {
      mapped = this.parser_.StubContainer(betterSymbol);
    }

    return mapped;
  }

  public override IEnumerable<ExternalTargetDependency> GetExternalDependencies(
      IBinarySchemaContainer container) {
    var selfTypeKey = container.Type.FullTypeKey;
    foreach (var member in container.Members.OfType<ISchemaValueMember>()) {
      if (member.MemberType is IIntegerMemberType integerMemberType) {
        if (integerMemberType.AccessChainToSizeOf is { } accessChainToSizeOf) {
          foreach (var dep in CollectExternalNodes_(
                       selfTypeKey,
                       accessChainToSizeOf)) {
            yield return dep;
          }
        }

        if (integerMemberType.PointerToAttribute is { } pointerToAttribute) {
          foreach (var dep in CollectExternalNodes_(
                       selfTypeKey,
                       pointerToAttribute.AccessChainToOtherMember)) {
            yield return dep;
          }

          if (pointerToAttribute.AccessChainToBaseMember is { } baseChain) {
            foreach (var dep in CollectExternalNodes_(selfTypeKey, baseChain)) {
              yield return dep;
            }
          }
        }
      } else if (member.MemberType is ISequenceMemberType {
                     PointersToElements: {
                         IsReadOnly: false,
                         BaseChain: { } ptrsBaseChain
                     }
                 }) {
        foreach (var dep in CollectExternalNodes_(selfTypeKey, ptrsBaseChain)) {
          yield return dep;
        }
      }
    }
  }

  private static IEnumerable<ExternalTargetDependency> CollectExternalNodes_(
      string selfTypeKey,
      IChain<IAccessChainNode> accessChain) {
    foreach (var node in accessChain.RootToTarget.Skip(1)) {
      if (node.ContainerTypeKey != selfTypeKey) {
        yield return new ExternalTargetDependency(
            node.ContainerTypeKey,
            node.MemberName);
      }
    }
  }

  public override string GetContainerTypeKey(IBinarySchemaContainer mapped)
    => mapped.Type.FullTypeKey;

  public override IBinarySchemaContainer ApplyExternalDependencies(
      IBinarySchemaContainer mapped,
      IReadOnlyCollection<string> trackedMemberNames)
    => mapped.WithTrackedMembers(trackedMemberNames);

  public override IBinarySchemaContainer ApplyExtraDiagnostics(
      IBinarySchemaContainer mapped,
      IReadOnlyCollection<DiagnosticModel> diagnostics)
    => mapped.WithExtraDiagnostics(diagnostics);

  protected override IncrementalValueProvider<EquatableArray<ExternalTargetDiagnostic>>?
      CreateGraphDiagnosticsProvider(
          IncrementalGeneratorInitializationContext context) {
    var nodesPerDecl =
        context.SyntaxProvider.CreateSyntaxProvider(
                   static (node, _) => node is TypeDeclarationSyntax,
                   static (ctx, _) => {
                     if (ctx.Node is not TypeDeclarationSyntax typeDecl ||
                         ctx.SemanticModel.GetDeclaredSymbol(typeDecl) is not INamedTypeSymbol symbol) {
                       return default;
                     }

                     return SectionGraphAnalyzer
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
            .Select((batches, _) =>
                        batches.SelectMany(b => b)
                               .ToEquatableArray());

    return allNodes.Select(
        (nodes, _) =>
            SectionGraphAnalyzer
                .Validate(nodes)
                .Select(d => new ExternalTargetDiagnostic(
                            d.TargetTypeKey,
                            d.Diagnostic))
                .ToEquatableArray());
  }

  protected override void InitializeAdditional(
      IncrementalGeneratorInitializationContext context) {
    var orphanAttrDiagnostics =
        context.SyntaxProvider.CreateSyntaxProvider(
                   static (node, _) => node is TypeDeclarationSyntax,
                   static (ctx, _) => {
                     if (ctx.Node is not TypeDeclarationSyntax typeDecl ||
                         ctx.SemanticModel.GetDeclaredSymbol(typeDecl) is not INamedTypeSymbol symbol) {
                       return EquatableArray<DiagnosticModel>.Empty;
                     }

                     return OrphanBinaryAttributeValidator
                         .GetDiagnostics(typeDecl, symbol)
                         .ToEquatableArray();
                   })
               .Where(diags => !diags.IsEmpty);

    context.RegisterSourceOutput(
        orphanAttrDiagnostics,
        static (outputContext, diags) => {
          foreach (var diag in diags) {
            outputContext.ReportDiagnostic(diag.ToDiagnostic());
          }
        });
  }

  public override IEnumerable<DiagnosticModel>
      GetDiagnosticsForMappedNamedType(IBinarySchemaContainer container)
    => container.DiagnosticModels;

  public override IEnumerable<(string fileName, string source)>
      GenerateSourcesForMappedNamedType(IBinarySchemaContainer container) {
    var uniqueName = container.Type.UniqueGeneratorName;

    if (container.NeedsRead || container.NeedsWrite) {
      var offsetsCode = this.offsetsImpl_.Generate(container);
      yield return ($"{uniqueName}_offsets.g", offsetsCode);
    }

    if (container.NeedsRead) {
      var readerCode = this.readerImpl_.Generate(container);
      yield return ($"{uniqueName}_reader.g", readerCode);
    }

    if (container.NeedsWrite) {
      var writerCode = this.writerImpl_.Generate(container);
      yield return ($"{uniqueName}_writer.g", writerCode);
    }
  }
}