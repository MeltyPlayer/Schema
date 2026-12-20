using System;
using System.IO;
using System.Linq;

using BenchmarkDotNet.Attributes;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using schema.binary;


namespace benchmarks;

[MemoryDiagnoser]
public class GeneratorThroughputBenchmarks {
  private CSharpCompilation baseCompilation_ = null!;
  private ISourceGenerator[] generators_ = [];

  private const string SAMPLE_SCHEMAS_ =
      """
      using System.Collections.Generic;
      using schema.binary;
      using schema.binary.attributes;

      namespace bench.generated;

      [BinarySchema]
      public partial struct Vec3 : IBinaryConvertible {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
      }

      [BinarySchema]
      public partial class MeshBody : IBinaryConvertible {
        [Magic("MESH")]
        private readonly string magic_ = "MESH";

        [ElementCount(IntegerType.Int32)]
        public Vec3[] Vertices { get; set; } = [];

        [WPointerTo(nameof(Name))]
        public uint NameOffset { get; private set; }

        [NullTerminated]
        public string Name { get; set; } = "";
      }

      [BinarySchema]
      [Chunks(Align = 4, EndTag = "END ")]
      public partial class Document : IBinaryConvertible {
        [ChunkCase("HDR ")]
        public partial Vec3? Header { get; }

        [ChunkCase("MESH")]
        public partial IReadOnlyList<MeshBody> Meshes { get; }
      }
      """;

  [GlobalSetup]
  public void Setup() {
    var syntaxTree = CSharpSyntaxTree.ParseText(SAMPLE_SCHEMAS_);
    var references = ((string) AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                     .Split(Path.PathSeparator)
                     .Select(static path => MetadataReference.CreateFromFile(path));

    this.baseCompilation_ = CSharpCompilation
                            .Create("BenchSchemas")
                            .AddReferences(references)
                            .AddSyntaxTrees(syntaxTree);

    this.generators_ = [
        new BinarySchemaGenerator().AsSourceGenerator(),
    ];
  }

  [Benchmark]
  public int RunBinarySchemaGenerator() {
    var driver = CSharpGeneratorDriver.Create(this.generators_);
    var result = driver.RunGenerators(this.baseCompilation_).GetRunResult();
    return result.GeneratedTrees.Length;
  }
}

