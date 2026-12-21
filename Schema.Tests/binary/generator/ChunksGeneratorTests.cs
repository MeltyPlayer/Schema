using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;


namespace schema.binary.generator;

internal sealed class ChunksGeneratorTests {
  [Test]
  public void TestChunksCodegenClassStructRepeatableDefaultEndTagAndDeserializeOnly() {
    const string src = """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.chunks;

        public interface IMyChunk { }

        [BinarySchema]
        public sealed partial class AlphaChunk : IBinaryConvertible, IMyChunk {
          public uint Id { get; set; }
        }

        [BinarySchema]
        public sealed partial class BetaChunk : IBinaryConvertible, IMyChunk {
          public ushort Val { get; set; }
        }

        [BinarySchema]
        public partial struct GammaStructChunk : IBinaryConvertible, IMyChunk {
          public byte Code { get; set; }
        }

        [BinarySchema]
        [Chunks(4, IntegerType.UInt32, EndTag = "END ", EndTagIncludesSize = false, Align = 4)]
        public sealed partial class ClassStringChunksDoc
            : IBinaryConvertible, IChunks<string, object> {
          public uint HeaderMagic { get; set; }

          [ChunkCase("ALPH")]
          public partial AlphaChunk? Alpha { get; }

          [ChunkCase("BETA")]
          public partial IReadOnlyList<BetaChunk> Betas { get; }

          [ChunkCase("GAMM")]
          public partial GammaStructChunk? Gamma { get; }

          [ChunkDefault]
          public partial IReadOnlyList<ChunkEntry<string, byte[]>> Unknowns { get; }
        }

        [BinarySchema]
        [Chunks<string, IMyChunk>(IntegerType.UInt32)]
        public sealed partial class InterfaceMappedChunksDoc
            : IBinaryConvertible, IChunks<string, IMyChunk> {
          [ChunkCase("ALPH")]
          public partial AlphaChunk? Alpha { get; }

          [ChunkDefault]
          public partial BetaChunk? Other { get; }
        }

        [BinarySchema]
        [Chunks<uint, object>(IntegerType.UInt16, IncludedHeaderBytes = 6)]
        public sealed partial class UIntChunksWithSingletonDefaultDoc
            : IBinaryConvertible, IChunks<uint, object> {
          [ChunkCase(1u)]
          public partial AlphaChunk? First { get; }

          [ChunkCase(2u)]
          public partial IReadOnlyList<BetaChunk> Repeated { get; }

          [ChunkDefault]
          public partial AlphaChunk? Fallback { get; }
        }

        [BinarySchema]
        [Chunks(IntegerType.UInt16, IntegerType.UInt32)]
        public partial struct StructChunksDoc : IBinaryConvertible, IChunks<ushort, object> {
          [ChunkCase((ushort) 10)]
          public partial AlphaChunk? Ten { get; }

          [ChunkDefault]
          public partial IReadOnlyList<ChunkEntry<ushort, byte[]>> Rest { get; }
        }

        [BinarySchema]
        [Chunks(4, IntegerType.UInt32)]
        public sealed partial class RepeatableDefaultNoCasesDoc
            : IBinaryConvertible, IChunks<string, object> {
          [ChunkDefault]
          public partial IReadOnlyList<ChunkEntry<string, byte[]>> Anything { get; }
        }

        [BinarySchema]
        [Chunks(4, IntegerType.UInt32, PreserveOrder = true)]
        public sealed partial class PreserveOrderReadOnlyDoc : IBinaryDeserializable {
          [ChunkCase("ALPH")]
          public partial AlphaChunk? Alpha { get; }

          [ChunkDefault]
          public partial BetaChunk? Other { get; }
        }
        """;

    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver.Create(new BinarySchemaGenerator().AsSourceGenerator());
    driver = (CSharpGeneratorDriver) driver.RunGeneratorsAndUpdateCompilation(
        compilation,
        out var outputCompilation,
        out var genDiagnostics);
    var compileErrors = outputCompilation.GetDiagnostics()
        .Where(d => d.Severity == DiagnosticSeverity.Error);
    Assert.IsEmpty(genDiagnostics.Concat(compileErrors).ToList());

    var generated = string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()));
    StringAssert.Contains("__schemaChunkDescriptors", generated);
    StringAssert.Contains("__schemaCaseTags", generated);
    StringAssert.Contains("AddUnknowns(string tag, byte[] bytes)", generated);
    StringAssert.Contains("ClearFallback()", generated);
    StringAssert.Contains("MoveChunk(int oldIndex, int newIndex)", generated);
    StringAssert.Contains("RemoveChunkAt(int index)", generated);
    StringAssert.Contains("ClearChunks()", generated);
  }

  [Test]
  public void TestUnorderedChunksWithoutInterfaceAndIntegerTagCodegen() {
    const string src = """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.uchunks;

        [BinarySchema]
        public sealed partial class SubChunkA : IBinaryConvertible {
          public uint Val { get; set; }
        }

        [BinarySchema]
        public sealed partial class SubChunkB : IBinaryConvertible {
          public ushort Val { get; set; }
        }

        [BinarySchema]
        [Chunks(4, IntegerType.UInt32, PreserveOrder = false, EndTag = "END!", EndTagIncludesSize = true, Align = 4)]
        public sealed partial class UnorderedStringChunksDoc : IBinaryDeserializable {
          [ChunkCase("AAAA")]
          public SubChunkA? SingleA { get; set; }

          [ChunkCase("BBBB")]
          public List<SubChunkB>? RepeatedB { get; set; }

          [ChunkDefault]
          public SubChunkB? DefaultB { get; set; }
        }

        [BinarySchema]
        [Chunks(IntegerType.UInt32, IntegerType.UInt16, PreserveOrder = false, IncludedHeaderBytes = 6)]
        public sealed partial class UnorderedUIntChunksDoc : IBinaryDeserializable {
          [ChunkCase(1u)]
          public SubChunkA? First { get; set; }

          [ChunkCase(2u)]
          public List<SubChunkB> Seconds { get; } = [];

          [ChunkDefault]
          public List<ChunkEntry<uint, byte[]>> Unknowns { get; } = [];
        }
        """;

    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver.Create(new BinarySchemaGenerator().AsSourceGenerator());
    driver = (CSharpGeneratorDriver) driver.RunGeneratorsAndUpdateCompilation(
        compilation,
        out var outputCompilation,
        out var genDiagnostics);
    var compileErrors = outputCompilation.GetDiagnostics()
        .Where(d => d.Severity == DiagnosticSeverity.Error);
    Assert.IsEmpty(genDiagnostics.Concat(compileErrors).ToList());

    var generated = string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()));
    StringAssert.Contains("UnpackAsciiTag32", generated);
    StringAssert.Contains("0x21444E45u", generated);
  }
}

