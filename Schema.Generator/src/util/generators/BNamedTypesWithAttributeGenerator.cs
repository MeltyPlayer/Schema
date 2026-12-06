using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary;


namespace schema.util.generators;

public abstract class BNamedTypesWithAttributeGenerator<TAttribute>
    : IIncrementalGenerator where TAttribute : Attribute {
  internal abstract bool FilterNamedTypesBeforeGenerating(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol symbol);

  internal abstract IEnumerable<(string fileName, string source)>
      GenerateSourcesForNamedType(
          INamedTypeSymbol symbol,
          SemanticModel semanticModel,
          TypeDeclarationSyntax syntax);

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

    var filteredSyntaxAndSymbolProvider = syntaxAndSymbolProvider.Where(
        syntaxAndSymbol
            => this.FilterNamedTypesBeforeGenerating(syntaxAndSymbol.syntax,
              syntaxAndSymbol.symbol!));

    context.RegisterSourceOutput(
        filteredSyntaxAndSymbolProvider.Collect()
                                       .Combine(context.CompilationProvider),
        (context, allPairsAndCompilation) => {
          var (allPairs, compilation) = allPairsAndCompilation;
          var seenSymbols = new HashSet<INamedTypeSymbol>(
              SymbolEqualityComparer.Default);

          foreach (var (syntax, symbol) in allPairs) {
            if (!seenSymbols.Add(symbol!)) {
              continue;
            }

            try {
              var semanticModel
                  = compilation.GetSemanticModel(syntax.SyntaxTree);
              foreach (var (fileName, source) in this
                           .GenerateSourcesForNamedType(
                               symbol!,
                               semanticModel,
                               syntax)) {
                context.AddSource(fileName, source);
              }
            } catch (Exception e) {
              context.ReportDiagnostic(
                  Rules.CreateExceptionDiagnostic(symbol!, e));
            }
          }
        });
  }
}