using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary;
using schema.util.symbols;


namespace schema.util.generators;

public abstract class BMappedNamedTypesWithAttributeGenerator<
    TAttribute, TMapped>
    : IIncrementalGenerator where TAttribute : Attribute {
  public abstract bool TryToMap(TypeDeclarationSyntax syntax,
                                INamedTypeSymbol typeSymbol,
                                BetterSymbolCache symbolCache,
                                out TMapped mapped);

  public abstract void PreprocessAllMapped(
      IReadOnlyDictionary<INamedTypeSymbol, TMapped> secondaries);

  public abstract IEnumerable<Diagnostic>
      GetDiagnosticsForMappedNamedType(TMapped mapped);

  public abstract IEnumerable<(string fileName, string source)>
      GenerateSourcesForMappedNamedType(TMapped mapped);

  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var syntaxAndSymbolProvider
        = context.SyntaxProvider
                 .CreateSyntaxProvider(
                     (syntaxNode, _)
                         => syntaxNode is AttributeSyntax attributeSyntax &&
                            AttributeSyntaxUtil
                                .IsPotentialAttributeSyntax<TAttribute>(
                                    attributeSyntax) &&
                            attributeSyntax.Parent?.Parent is
                                TypeDeclarationSyntax,
                     (context, _) => {
                       var attributeSyntax = (AttributeSyntax) context.Node;
                       if (!AttributeSyntaxUtil
                               .IsExactAttributeType<TAttribute>(
                                   context.SemanticModel,
                                   attributeSyntax)) {
                         return default;
                       }

                       var syntax
                           = (attributeSyntax.Parent?.Parent as
                               TypeDeclarationSyntax)!;
                       var symbol
                           = context.SemanticModel.GetDeclaredSymbol(syntax) as
                               INamedTypeSymbol;
                       return (syntax, symbol);
                     })
                 .Where(pair => pair.symbol != null);

    context.RegisterSourceOutput(
        syntaxAndSymbolProvider.Collect().Combine(context.CompilationProvider),
        (context, allPairsAndCompilation) => {
          var (allPairs, compilation) = allPairsAndCompilation;
          var symbolCache = new BetterSymbolCache(compilation);

          var mappedBySymbol = new Dictionary<INamedTypeSymbol, TMapped>(
              SymbolEqualityComparer.Default);
          foreach (var (syntax, symbol) in allPairs) {
            if (mappedBySymbol.ContainsKey(symbol!)) {
              continue;
            }

            try {
              if (this.TryToMap(syntax,
                                symbol!,
                                symbolCache,
                                out var mapped)) {
                mappedBySymbol[symbol!] = mapped;
              }
            } catch (Exception ex) {
              context.ReportDiagnostic(
                  Rules.CreateExceptionDiagnostic(symbol!, ex));
            }
          }

          this.PreprocessAllMapped(mappedBySymbol);

          foreach (var kvp in mappedBySymbol) {
            var mapped = kvp.Value;

            try {
              foreach (var diagnostic in this.GetDiagnosticsForMappedNamedType(
                             mapped)) {
                context.ReportDiagnostic(diagnostic);
              }

              foreach (var (fileName, source) in this
                           .GenerateSourcesForMappedNamedType(mapped)) {
                context.AddSource(fileName, source);
              }
            } catch (Exception ex) {
              context.ReportDiagnostic(
                  Rules.CreateExceptionDiagnostic(
                      kvp.Key,
                      ex));
            }
          }
        });
  }
}