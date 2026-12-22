using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.bitfield;
using schema.binary.codegen;
using schema.binary.validators;
using schema.util.strings;
using schema.util.symbols;

#pragma warning disable CS8604


namespace schema.binary;

internal static class BinarySchemaTestUtil {
  public static CSharpCompilation Compilation =
      CSharpCompilation
          .Create("test")
          .AddReferences(
              ((string) AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
              .Split(Path.PathSeparator)
              .Select(path => MetadataReference.CreateFromFile(path)));

  public static IBinarySchemaContainer ParseFirst(string src)
    => ParseAll(src).First();

  public static IReadOnlyList<IBinarySchemaContainer> ParseAll(string src) {
    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation.Clone()
                                          .AddSyntaxTrees(syntaxTree);

    var symbolCache = new BetterSymbolCache(compilation);
    var semanticModel = compilation.GetSemanticModel(syntaxTree);

    var structures = syntaxTree
                     .GetRoot()
                     .DescendantTokens()
                     .Where(t => t is {
                         Text: "BinarySchema", Parent.Parent: AttributeSyntax
                     })
                     .Select(t => t.Parent?.Parent as AttributeSyntax)
                     .Select(attributeSyntax => {
                               var attributeSpan = attributeSyntax!.FullSpan;

                               var containerIndex = src.IndexOfFirst(
                                   [
                                       "class",
                                       "struct",
                                       "record"
                                   ],
                                   attributeSpan.Start +
                                   attributeSpan.Length);
                               var containerNameIndex
                                   = src.IndexOf(' ', containerIndex) + 1;
                               var containerNameLength =
                                   src.IndexOfFirst(
                                       [' ', '('],
                                       containerNameIndex) -
                                   containerNameIndex;

                               var typeName = src.Substring(
                                   containerNameIndex,
                                   containerNameLength);
                               var angleBracketIndex = typeName.IndexOf('<');
                               if (angleBracketIndex > -1) {
                                 typeName
                                     = typeName.Substring(
                                         0,
                                         angleBracketIndex);
                               }

                               var typeNode = syntaxTree.GetRoot()
                                   .DescendantTokens()
                                   .Single(t =>
                                               t.Text ==
                                               typeName &&
                                               t.Parent is
                                                   ClassDeclarationSyntax
                                                   or StructDeclarationSyntax
                                                   or RecordDeclarationSyntax
                                   )
                                   .Parent;

                               var symbol
                                   = semanticModel
                                       .GetDeclaredSymbol(typeNode);
                               var namedTypeSymbol
                                   = symbol as INamedTypeSymbol;

                               return new BinarySchemaContainerParser()
                                   .ParseContainer(
                                       symbolCache.FromType(namedTypeSymbol));
                             })
                     .ToArray();

    var sectionNodes = GraphValidator.ExtractNodesFromCompilation(compilation);
    var trackedTypeKeys = GraphValidator.GetScopeTrackedTypeKeys(sectionNodes);
    if (!trackedTypeKeys.IsEmpty) {
      var trackedSet = new HashSet<string>(trackedTypeKeys, StringComparer.Ordinal);
      for (var i = 0; i < structures.Length; ++i) {
        var key = structures[i].Type.FullTypeKey;
        if (trackedSet.Contains(key)) {
          structures[i] = structures[i].WithExternalMemberTracking(true);
        }
        if (trackedSet.Contains("soa:" + key)) {
          structures[i] = structures[i].WithStructOfArraysTarget(true);
        }
      }
    }

    var sectionDiagnostics = GraphValidator.Validate(sectionNodes);
    if (!sectionDiagnostics.IsEmpty) {
      var diagsByKey = new Dictionary<string, List<schema.util.diagnostics.DiagnosticModel>>(
          StringComparer.Ordinal);
      foreach (var diag in sectionDiagnostics) {
        if (!diagsByKey.TryGetValue(diag.TargetTypeKey, out var list)) {
          list = [];
          diagsByKey[diag.TargetTypeKey] = list;
        }
        list.Add(diag.Diagnostic);
      }

      var containerKeys = new HashSet<string>(
          structures.Select(s => s.Type.FullTypeKey),
          StringComparer.Ordinal);
      for (var i = 0; i < structures.Length; ++i) {
        var key = structures[i].Type.FullTypeKey;
        if (diagsByKey.TryGetValue(key, out var matching)) {
          structures[i] = structures[i].WithExtraDiagnostics(matching);
        }
      }

      if (structures.Length > 0) {
        var orphanDiags = diagsByKey
                          .Where(kvp => !containerKeys.Contains(kvp.Key))
                          .SelectMany(kvp => kvp.Value)
                          .ToArray();
        if (orphanDiags.Length > 0) {
          structures[0] = structures[0].WithExtraDiagnostics(orphanDiags);
        }
      }
    }

    return structures;
  }

  public static IReadOnlyList<Diagnostic> GetAllDiagnostics(string src) {
    ValidatorManager.EnsureInitialized();
    var allDiags = new List<Diagnostic>();
    var structures = ParseAll(src);
    allDiags.AddRange(structures.SelectMany(s => s.Diagnostics));

    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation.Clone()
                                          .AddSyntaxTrees(syntaxTree);
    var semanticModel = compilation.GetSemanticModel(syntaxTree);
    foreach (var typeDecl in syntaxTree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()) {
      if (semanticModel.GetDeclaredSymbol(typeDecl) is INamedTypeSymbol symbol) {
        allDiags.AddRange(
            OrphanBinaryAttributeValidator
                .GetDiagnostics(typeDecl, symbol, compilation)
                .Select(d => d.ToDiagnostic()));
      }
    }

    return allDiags;
  }

  public static void AssertDiagnostics(
      IReadOnlyList<Diagnostic> actualDiagnostics,
      params DiagnosticDescriptor[] expectedDiagnostics) {
    var message = "";


    if (actualDiagnostics.Count != expectedDiagnostics.Length) {
      message +=
          $"Expected {expectedDiagnostics.Length} diagnostics but got {actualDiagnostics.Count}.\n";
    }

    bool[] actualMatches = new bool[actualDiagnostics.Count];
    bool[] expectedMatches = new bool[expectedDiagnostics.Length];

    for (var a = 0; a < actualDiagnostics.Count; ++a) {
      var actualDiagnostic = actualDiagnostics[a];

      for (var e = 0; e < expectedDiagnostics.Length; ++e) {
        if (expectedMatches[e]) {
          continue;
        }

        var expectedDiagnostic = expectedDiagnostics[e];
        if (actualDiagnostic.Descriptor.Equals(expectedDiagnostic)) {
          actualMatches[a] = true;
          expectedMatches[e] = true;
          break;
        }
      }
    }

    var allActualMatched = actualMatches.All(value => value);
    var allExpectedMatched = expectedMatches.All(value => value);

    if (allActualMatched && allExpectedMatched) {
      return;
    }

    if (!allActualMatched) {
      message += "\n";
      message += "Unexpected actual diagnostics:\n";

      var i = 0;
      foreach (var (hadMatch, actualDiagnostic) in actualMatches.Zip(
                   actualDiagnostics)) {
        if (hadMatch) {
          continue;
        }

        message += $" {i++}) {actualDiagnostic.GetMessage()}\n";
      }
    }

    if (!allExpectedMatched) {
      message += "\n";
      message += "Unmatched expected diagnostics:\n";

      var i = 0;
      foreach (var (hadMatch, expectedDiagnostic) in Enumerable.Zip(
                   expectedMatches,
                   expectedDiagnostics)) {
        if (hadMatch) {
          continue;
        }

        message += $" {i++}) {expectedDiagnostic.MessageFormat}\n";
      }
    }

    if (message.Length != 0) {
      Assert.Fail(message);
    }
  }

  public static (string Offsets, string Reader, string Writer) GenerateAll(
      string src) {
    ValidatorManager.EnsureInitialized();

    var structure = BinarySchemaTestUtil.ParseFirst(src);
    Assert.IsEmpty(structure.Diagnostics);

    return (
        new BinarySchemaOffsetsGenerator().Generate(structure),
        new BinarySchemaReaderGenerator().Generate(structure),
        new BinarySchemaWriterGenerator().Generate(structure));
  }

  public static IReadOnlyList<string> GenerateFiles(string src) {
    ValidatorManager.EnsureInitialized();
    var structures = ParseAll(src);
    var fileGen = new BinarySchemaFileGenerator();
    return structures.Select(s => {
      Assert.IsEmpty(s.Diagnostics, $"Unexpected diagnostics on {s.Type.Name}");
      return fileGen.Generate(s);
    }).ToArray();
  }

  public static void AssertGenerated(string src,
                                     string expectedReader,
                                     string expectedWriter)
    => AssertGenerated(src, "", expectedReader, expectedWriter);

  public static void AssertGenerated(string src,
                                     string expectedOffsets,
                                     string expectedReader,
                                     string expectedWriter) {
    ValidatorManager.EnsureInitialized();

    var structure = BinarySchemaTestUtil.ParseFirst(src);
    Assert.IsEmpty(structure.Diagnostics);

    var actualOffsets = new BinarySchemaOffsetsGenerator().Generate(structure);
    var actualReader = new BinarySchemaReaderGenerator().Generate(structure);
    var actualWriter = new BinarySchemaWriterGenerator().Generate(structure);

    AssertStringsEqual_(expectedOffsets.ReplaceLineEndings(),
                        actualOffsets.ReplaceLineEndings());
    AssertStringsEqual_(expectedReader.ReplaceLineEndings(),
                        actualReader.ReplaceLineEndings());
    AssertStringsEqual_(expectedWriter.ReplaceLineEndings(),
                        actualWriter.ReplaceLineEndings());
  }

  public static (GeneratorDriverRunResult Result, Compilation OutputCompilation)
      CompileWithGenerators(
          string source,
          bool assertNoErrors = true,
          params IIncrementalGenerator[] generators) {
    var syntaxTree = CSharpSyntaxTree.ParseText(source);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                                          .AddSyntaxTrees(syntaxTree);
    var activeGenerators = generators.Length > 0
        ? generators
        : [new BinarySchemaGenerator(), new BitFieldGenerator()];
    var driver = CSharpGeneratorDriver.Create(
        activeGenerators.Select(g => g.AsSourceGenerator()).ToArray());
    driver = (CSharpGeneratorDriver) driver.RunGeneratorsAndUpdateCompilation(
        compilation,
        out var outputCompilation,
        out var genDiagnostics);
    var result = driver.GetRunResult();
    if (assertNoErrors) {
      Assert.IsEmpty(genDiagnostics);
      Assert.IsEmpty(result.Diagnostics);
      var compileErrors = outputCompilation.GetDiagnostics()
          .Where(d => d.Severity == DiagnosticSeverity.Error)
          .ToArray();
      Assert.IsEmpty(compileErrors);
    }
    return (result, outputCompilation);
  }

  public static IReadOnlyList<string> CompileAndGenerateSources(
      string source,
      params IIncrementalGenerator[] generators) {
    var (result, _) = CompileWithGenerators(source, assertNoErrors: true, generators);
    return result.GeneratedTrees.Select(t => t.ToString()).ToArray();
  }

  public static string CompileAndGenerate(
      string source,
      params IIncrementalGenerator[] generators)
    => string.Join("\n", CompileAndGenerateSources(source, generators));

  public static void AssertReaderGenerated(string src,
                                           string expectedOffsets,
                                           string expectedReader)
    => AssertSingleGeneratorOutput_(src, expectedOffsets, expectedReader, isReader: true);

  public static void AssertWriterGenerated(string src,
                                           string expectedOffsets,
                                           string expectedWriter)
    => AssertSingleGeneratorOutput_(src, expectedOffsets, expectedWriter, isReader: false);

  private static void AssertSingleGeneratorOutput_(
      string src,
      string expectedOffsets,
      string expectedCode,
      bool isReader) {
    ValidatorManager.EnsureInitialized();

    var structure = BinarySchemaTestUtil.ParseFirst(src);
    Assert.IsEmpty(structure.Diagnostics);

    var actualOffsets = new BinarySchemaOffsetsGenerator().Generate(structure);
    var actualCode = isReader
        ? new BinarySchemaReaderGenerator().Generate(structure)
        : new BinarySchemaWriterGenerator().Generate(structure);

    AssertStringsEqual_(expectedOffsets.ReplaceLineEndings(),
                        actualOffsets.ReplaceLineEndings());
    AssertStringsEqual_(expectedCode.ReplaceLineEndings(),
                        actualCode.ReplaceLineEndings());
  }

  private static void AssertStringsEqual_(string expected, string actual) {
    if (expected != actual) {
      Assert.Fail($""""
                   Unexpected strings found.

                   Got:
                   """
                   {actual}
                   """

                   Expected:
                   """
                   {expected}
                   """
                   """");
    }
  }

  public static void AssertGeneratedForAll(
      string src,
      params (string, string)[] expectedReadersAndWriters) {
    var structures = BinarySchemaTestUtil.ParseAll(src).ToArray();
    Assert.AreEqual(expectedReadersAndWriters.Length, structures.Length);
    for (var i = 0; i < structures.Length; ++i) {
      var (expectedReader, expectedWriter) = expectedReadersAndWriters[i];
      var structure = structures[i];

      Assert.IsEmpty(structure.Diagnostics);

      var actualReader =
          new BinarySchemaReaderGenerator().Generate(structure);
      var actualWriter =
          new BinarySchemaWriterGenerator().Generate(structure);

      AssertStringsEqual_(expectedReader.ReplaceLineEndings(),
                          actualReader.ReplaceLineEndings());
      AssertStringsEqual_(expectedWriter.ReplaceLineEndings(),
                          actualWriter.ReplaceLineEndings());
    }
  }

  public static BitFieldContainerModel ParseFirstBitField(string src) {
    ValidatorManager.EnsureInitialized();
    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = Compilation.Clone().AddSyntaxTrees(syntaxTree);
    var symbolCache = new BetterSymbolCache(compilation);
    var semanticModel = compilation.GetSemanticModel(syntaxTree);
    foreach (var typeDecl in syntaxTree.GetRoot()
                                       .DescendantNodes()
                                       .OfType<TypeDeclarationSyntax>()) {
      if (semanticModel.GetDeclaredSymbol(typeDecl) is INamedTypeSymbol symbol &&
          symbol.GetAttributes().Any(
              a => a.AttributeClass?.Name == nameof(BitFieldSchemaAttribute) &&
                   a.AttributeClass?.ContainingNamespace.ToDisplayString() ==
                   "schema.binary.attributes")) {
        return BitFieldParser.Parse(symbolCache.FromType(symbol));
      }
    }

    throw new InvalidOperationException("No [BitFieldSchema] type found in source.");
  }

  public static void AssertBitFieldGenerated(string src, string expected) {
    var model = ParseFirstBitField(src);
    Assert.IsEmpty(model.DiagnosticModels);
    var actual = BitFieldGenerator.GenerateCode(model);
    AssertStringsEqual_(expected.ReplaceLineEndings(), actual.ReplaceLineEndings());
  }
}