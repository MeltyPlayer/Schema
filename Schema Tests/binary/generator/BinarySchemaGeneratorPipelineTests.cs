using System.Linq;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

using schema.autoInterface;


namespace schema.binary.text;

internal class BinarySchemaGeneratorPipelineTests {
  private static GeneratorDriverRunResult RunGenerators_(
      string source,
      params IIncrementalGenerator[] generators) {
    var syntaxTree = CSharpSyntaxTree.ParseText(source);
    var compilation = BinarySchemaTestUtil.Compilation.Clone()
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver.Create(
        generators.Select(g => g.AsSourceGenerator()).ToArray());
    return driver.RunGenerators(compilation).GetRunResult();
  }

  [Test]
  public void TestQualifiedAttributeAndIgnoresUnrelatedAttribute() {
    var result = RunGenerators_(
        """
        using System;
        using schema.binary;

        namespace other.lib {
          [AttributeUsage(AttributeTargets.Class)]
          public sealed class BinarySchemaAttribute : Attribute;

          [AttributeUsage(AttributeTargets.Class)]
          public sealed class GenerateInterfaceAttribute : Attribute;

          [BinarySchema]
          public class UnrelatedClass {
            public int Value { get; set; }
          }

          [GenerateInterface]
          public class UnrelatedInterfaceTarget {
            public int Value { get; set; }
          }
        }

        namespace foo.bar {
          [schema.binary.BinarySchema]
          [schema.autoInterface.GenerateInterface]
          public partial class QualifiedTarget : IBinaryConvertible {
            public byte Value { get; set; }
          }

          [global::schema.binary.BinarySchemaAttribute]
          public partial class GlobalQualifiedTarget : IBinaryConvertible {
            public short Value { get; set; }
          }
        }
        """,
        new BinarySchemaGenerator(),
        new AutoInterfaceTypeGenerator());

    Assert.IsEmpty(result.Diagnostics);

    var hintNames = result.Results
                          .SelectMany(r => r.GeneratedSources)
                          .Select(s => s.HintName)
                          .ToArray();
    CollectionAssert.AreEquivalent(
        new[] {
            "foo.bar.QualifiedTarget_0_offsets.g.cs",
            "foo.bar.QualifiedTarget_0_reader.g.cs",
            "foo.bar.QualifiedTarget_0_writer.g.cs",
            "foo.bar.QualifiedTarget_0_interface.g.cs",
            "foo.bar.GlobalQualifiedTarget_0_offsets.g.cs",
            "foo.bar.GlobalQualifiedTarget_0_reader.g.cs",
            "foo.bar.GlobalQualifiedTarget_0_writer.g.cs",
        },
        hintNames);
  }

  [Test]
  public void TestDuplicatePartialDeclarationsWithAttributesAreDeduplicated() {
    var result = RunGenerators_(
        """
        using schema.autoInterface;
        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        [GenerateInterface]
        public partial class SplitType : IBinaryConvertible {
          public byte First { get; set; }
        }

        [BinarySchema]
        [GenerateInterface]
        public partial class SplitType {
          public ushort Second { get; set; }
        }
        """,
        new BinarySchemaGenerator(),
        new AutoInterfaceTypeGenerator());

    Assert.IsEmpty(result.Diagnostics);

    var generatedByHint = result.Results
                                .SelectMany(r => r.GeneratedSources)
                                .ToDictionary(s => s.HintName,
                                              s => s.SourceText.ToString());
    Assert.AreEqual(4, generatedByHint.Count);
    StringAssert.Contains(
        "this.First = br.ReadByte();",
        generatedByHint["foo.bar.SplitType_0_reader.g.cs"]);
    StringAssert.Contains(
        "this.Second = br.ReadUInt16();",
        generatedByHint["foo.bar.SplitType_0_reader.g.cs"]);
  }

  [Test]
  public void TestConcurrentGeneratorRunsAreThreadSafe() {
    Parallel.For(0, 16, i => {
      var result = RunGenerators_(
          $$"""
          using schema.binary;
          using schema.binary.attributes;

          namespace foo.concurrent{{i}};

          [BinarySchema]
          public partial class GenericWrapper<T> : IBinaryConvertible
              where T : IBinaryConvertible, new() {
            public byte Tag { get; set; }
            public T Payload { get; set; } = new();
          }
          """,
          new BinarySchemaGenerator());

      Assert.IsEmpty(result.Diagnostics);
      var generated = result.Results
                            .SelectMany(r => r.GeneratedSources)
                            .Select(s => s.HintName)
                            .ToArray();
      Assert.AreEqual(3, generated.Length);
    });
  }

  protected static (GeneratorDriver Driver,
                    Compilation Compilation,
                    GeneratorDriverRunResult Result)
      CreateAndRunIncremental_(
          string source,
          string path = "TestFile.cs",
          params IIncrementalGenerator[] generators) {
    var syntaxTree = CSharpSyntaxTree.ParseText(source, path: path);
    var compilation = BinarySchemaTestUtil.Compilation.Clone()
                                          .AddSyntaxTrees(syntaxTree);
    GeneratorDriver driver = CSharpGeneratorDriver.Create(
        generators.Select(g => g.AsSourceGenerator()).ToArray(),
        driverOptions: new GeneratorDriverOptions(
            IncrementalGeneratorOutputKind.None,
            trackIncrementalGeneratorSteps: true));
    driver = driver.RunGenerators(compilation);
    return (driver, compilation, driver.GetRunResult());
  }

  protected static (GeneratorDriver Driver,
                    Compilation Compilation,
                    GeneratorDriverRunResult Result)
      UpdateSourceAndRunIncremental_(
          GeneratorDriver driver,
          Compilation previousCompilation,
          string newSource,
          string path = "TestFile.cs") {
    var oldTree = previousCompilation.SyntaxTrees.Single(t => t.FilePath == path);
    var newTree = CSharpSyntaxTree.ParseText(newSource, path: path);
    var newCompilation = previousCompilation.ReplaceSyntaxTree(oldTree, newTree);
    driver = driver.RunGenerators(newCompilation);
    return (driver, newCompilation, driver.GetRunResult());
  }

  [Test]
  public void TestIncrementalStepTrackingDriverHarnessCapturesSteps() {
    var source = """
                 using schema.binary;

                 namespace foo.bar;

                 [BinarySchema]
                 public partial class TrackedSample : IBinaryConvertible {
                   public byte Value { get; set; }
                 }
                 """;
    var (driver, compilation, firstResult) = CreateAndRunIncremental_(
        source,
        generators: new BinarySchemaGenerator());
    Assert.IsEmpty(firstResult.Diagnostics);
    Assert.IsNotEmpty(firstResult.Results[0].TrackedOutputSteps);

    // Re-running with the same Compilation instance hits Roslyn's Cached/Unchanged paths.
    var nextDriver = driver.RunGenerators(compilation);
    var reasons = nextDriver.GetRunResult()
                            .Results[0]
                            .TrackedOutputSteps
                            .SelectMany(kvp => kvp.Value)
                            .SelectMany(step => step.Outputs)
                            .Select(o => o.Reason)
                            .ToArray();
    Assert.IsNotEmpty(reasons);
    Assert.IsTrue(reasons.All(r => r is IncrementalStepRunReason.Cached
                                       or IncrementalStepRunReason.Unchanged));

    // Also verify UpdateSourceAndRunIncremental_ runs cleanly after a text edit.
    var (_, _, editedResult) = UpdateSourceAndRunIncremental_(
        driver,
        compilation,
        source + "\n// comment");
    Assert.IsEmpty(editedResult.Diagnostics);
  }

  [Test]
  public void TestAutoInterfaceCachesUnmodifiedTypesAcrossEdits() {
    var sourceV1 = """
                   using schema.autoInterface;

                   namespace foo.bar;

                   [GenerateInterface]
                   public partial class TypeA {
                     public int PropA { get; set; }
                   }

                   [GenerateInterface]
                   public partial class TypeB {
                     public string PropB { get; set; } = "";
                   }

                   public class UnrelatedHelper {
                     public int Compute() => 1;
                   }
                   """;
    var (driver, compilation, firstResult) = CreateAndRunIncremental_(
        sourceV1,
        generators: new AutoInterfaceTypeGenerator());
    Assert.IsEmpty(firstResult.Diagnostics);
    Assert.AreEqual(2, firstResult.Results[0].GeneratedSources.Length);

    // Editing only TypeA and UnrelatedHelper must leave TypeB cached/unchanged!
    var sourceV2 = """
                   using schema.autoInterface;

                   namespace foo.bar;

                   [GenerateInterface]
                   public partial class TypeA {
                     public int PropA { get; set; }
                     public byte Extra { get; set; }
                   }

                   [GenerateInterface]
                   public partial class TypeB {
                     public string PropB { get; set; } = "";
                   }

                   public class UnrelatedHelper {
                     public int Compute() => 42;
                   }
                   """;
    var (driver2, compilation2, secondResult) = UpdateSourceAndRunIncremental_(
        driver,
        compilation,
        sourceV2);
    Assert.IsEmpty(secondResult.Diagnostics);

    var outputSteps = secondResult.Results[0]
                                  .TrackedOutputSteps
                                  .SelectMany(kvp => kvp.Value)
                                  .SelectMany(s => s.Outputs)
                                  .Select(o => o.Reason)
                                  .ToArray();
    Assert.IsTrue(outputSteps.Contains(IncrementalStepRunReason.Modified));
    Assert.IsTrue(outputSteps.Any(r => r is IncrementalStepRunReason.Cached
                                         or IncrementalStepRunReason.Unchanged));

    // Editing only UnrelatedHelper must leave BOTH TypeA and TypeB cached/unchanged!
    var sourceV3 = sourceV2.Replace("=> 42;", "=> 99;");
    var (_, _, thirdResult) = UpdateSourceAndRunIncremental_(
        driver2,
        compilation2,
        sourceV3);
    Assert.IsEmpty(thirdResult.Diagnostics);

    var v3Reasons = thirdResult.Results[0]
                               .TrackedOutputSteps
                               .SelectMany(kvp => kvp.Value)
                               .SelectMany(s => s.Outputs)
                               .Select(o => o.Reason)
                               .ToArray();
    Assert.IsNotEmpty(v3Reasons);
    Assert.IsTrue(v3Reasons.All(r => r is IncrementalStepRunReason.Cached
                                       or IncrementalStepRunReason.Unchanged));
  }
}