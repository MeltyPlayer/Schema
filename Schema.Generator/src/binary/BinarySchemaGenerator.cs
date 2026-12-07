using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.binary.text;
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

  public override bool TryToMap(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache,
      out IBinarySchemaContainer mapped) {
    var betterSymbol = symbolCache.FromType(typeSymbol);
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

    return true;
  }

  public override void PreprocessAllMapped(
      IDictionary<INamedTypeSymbol, IBinarySchemaContainer>
          containerByNamedTypeSymbol) {
    // Hooks up size of dependencies.
    var trackedMembersByContainerKey = new Dictionary<string, HashSet<string>>();
    var sizeOfMemberInBytesDependencyFixer =
        new WSizeOfMemberInBytesDependencyFixer();
    foreach (var container in containerByNamedTypeSymbol.Values) {
      foreach (var member in container.Members.OfType<ISchemaValueMember>()) {
        if (member.MemberType is IIntegerMemberType integerMemberType) {
          if (integerMemberType.AccessChainToSizeOf != null) {
            sizeOfMemberInBytesDependencyFixer.CollectDependencies(
                trackedMembersByContainerKey,
                integerMemberType.AccessChainToSizeOf);
          }

          var pointerToAttribute = integerMemberType.PointerToAttribute;
          if (pointerToAttribute != null) {
            sizeOfMemberInBytesDependencyFixer.CollectDependencies(
                trackedMembersByContainerKey,
                pointerToAttribute.AccessChainToOtherMember);
          }
        }
      }
    }

    if (trackedMembersByContainerKey.Count == 0) {
      return;
    }

    foreach (var key in containerByNamedTypeSymbol.Keys.ToArray()) {
      var container = containerByNamedTypeSymbol[key];
      if (trackedMembersByContainerKey.TryGetValue(
              container.Type.FullTypeKey,
              out var memberNames)) {
        containerByNamedTypeSymbol[key] =
            container.WithTrackedMembers(memberNames);
      }
    }
  }

  public override IEnumerable<Diagnostic> GetDiagnosticsForMappedNamedType(
      IBinarySchemaContainer container)
    => container.DiagnosticModels.Select(d => d.ToDiagnostic());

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