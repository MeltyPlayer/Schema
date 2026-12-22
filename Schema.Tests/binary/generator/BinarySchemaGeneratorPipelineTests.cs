using System.Linq;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

using schema.autoInterface;
using schema.binary.validators;
using schema.util.symbols;


namespace schema.binary.generator;

internal class BinarySchemaGeneratorPipelineTests {
  private static GeneratorDriver CreateIncrementalDriver_()
    => CSharpGeneratorDriver.Create(
        [new BinarySchemaGenerator().AsSourceGenerator()],
        driverOptions: new GeneratorDriverOptions(
            IncrementalGeneratorOutputKind.None,
            trackIncrementalGeneratorSteps: true));

  private static GeneratorDriverRunResult RunBinarySchemaGenerator_(
      Compilation compilation)
    => CSharpGeneratorDriver.Create(new BinarySchemaGenerator())
                            .RunGenerators(compilation)
                            .GetRunResult();

  private static GeneratorDriverRunResult RunGenerators_(
      string source,
      params IIncrementalGenerator[] generators)
    => BinarySchemaTestUtil.CompileWithGenerators(
        source,
        assertNoErrors: false,
        generators).Result;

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
            "foo.bar.QualifiedTarget_0.g.cs",
            "foo.bar.QualifiedTarget_0_interface.g.cs",
            "foo.bar.GlobalQualifiedTarget_0.g.cs",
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
    Assert.AreEqual(2, generatedByHint.Count);
    var generated = generatedByHint["foo.bar.SplitType_0.g.cs"];
    StringAssert.Contains("public const int SCHEMA_SIZE = 0x3;", generated);
    StringAssert.Contains("this.First = br.ReadByte();", generated);
    StringAssert.Contains("this.Second = br.ReadUInt16();", generated);
    StringAssert.Contains("bw.WriteByte(this.First);", generated);
    StringAssert.Contains("bw.WriteUInt16(this.Second);", generated);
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
      Assert.AreEqual(1, generated.Length);
      Assert.AreEqual($"foo.concurrent{i}.GenericWrapper_1.g.cs", generated[0]);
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

  [Test]
  public void TestBinarySchemaCachesUnmodifiedTypesAcrossEdits() {
    var sourceV1 = """
                   using schema.binary;

                   namespace foo.bar;

                   [BinarySchema]
                   public partial class TypeFoo : IBinaryConvertible {
                     public int FooValue { get; set; }
                   }

                   [BinarySchema]
                   public partial class TypeBar : IBinaryConvertible {
                     public ushort BarValue { get; set; }
                   }

                   public class UnrelatedHelper {
                     public int Compute() => 1;
                   }
                   """;
    var (driver, compilation, firstResult) = CreateAndRunIncremental_(
        sourceV1,
        generators: new BinarySchemaGenerator());
    Assert.IsEmpty(firstResult.Diagnostics);
    Assert.AreEqual(2, firstResult.Results[0].GeneratedSources.Length);

    // Editing only TypeFoo must leave TypeBar's outputs Cached / Unchanged.
    var sourceV2 = """
                   using schema.binary;

                   namespace foo.bar;

                   [BinarySchema]
                   public partial class TypeFoo : IBinaryConvertible {
                     public int FooValue { get; set; }
                     public byte ExtraByte { get; set; }
                   }

                   [BinarySchema]
                   public partial class TypeBar : IBinaryConvertible {
                     public ushort BarValue { get; set; }
                   }

                   public class UnrelatedHelper {
                     public int Compute() => 1;
                   }
                   """;
    var (driver2, compilation2, secondResult) = UpdateSourceAndRunIncremental_(
        driver,
        compilation,
        sourceV2);
    Assert.IsEmpty(secondResult.Diagnostics);

    var outputReasonsV2 = secondResult.Results[0]
                                      .TrackedOutputSteps
                                      .SelectMany(kvp => kvp.Value)
                                      .SelectMany(s => s.Outputs)
                                      .Select(o => o.Reason)
                                      .ToArray();
    Assert.AreEqual(
        1,
        outputReasonsV2.Count(r => r == IncrementalStepRunReason.Modified));
    Assert.AreEqual(
        1,
        outputReasonsV2.Count(r => r is IncrementalStepRunReason.Cached
                                     or IncrementalStepRunReason.Unchanged));

    // Editing only UnrelatedHelper must leave BOTH outputs Cached / Unchanged.
    var sourceV3 = sourceV2.Replace("=> 1;", "=> 99;");
    var (_, _, thirdResult) = UpdateSourceAndRunIncremental_(
        driver2,
        compilation2,
        sourceV3);
    Assert.IsEmpty(thirdResult.Diagnostics);

    var outputReasonsV3 = thirdResult.Results[0]
                                     .TrackedOutputSteps
                                     .SelectMany(kvp => kvp.Value)
                                     .SelectMany(s => s.Outputs)
                                     .Select(o => o.Reason)
                                     .ToArray();
    Assert.AreEqual(2, outputReasonsV3.Length);
    Assert.IsTrue(
        outputReasonsV3.All(r => r is IncrementalStepRunReason.Cached
                                   or IncrementalStepRunReason.Unchanged));
  }

  [Test]
  public void TestBinarySchemaCrossContainerDependencyInvalidatesOnlyAffectedContainers() {
    var sourceV1 = """
                   using schema.binary;
                   using schema.binary.attributes;

                   namespace foo.deps;

                   [BinarySchema]
                   public partial class ChildContainer : IBinarySerializable {
                     [ElementCount(IntegerType.Byte)]
                     public byte[] Data { get; set; } = [];
                   }

                   [BinarySchema]
                   public partial class ParentContainer : IBinarySerializable {
                     public uint Tag { get; set; }
                     public ChildContainer Child { get; } = new();
                   }

                   [BinarySchema]
                   public partial class UnrelatedContainer : IBinaryConvertible {
                     public int Count { get; set; }
                   }
                   """;
    var (driver, compilation, firstResult) = CreateAndRunIncremental_(
        sourceV1,
        generators: new BinarySchemaGenerator());
    Assert.IsEmpty(firstResult.Diagnostics);
    var childWriterV1 =
        firstResult.Results[0]
                   .GeneratedSources
                   .Single(s => s.HintName == "foo.deps.ChildContainer_0.g.cs")
                   .SourceText
                   .ToString();
    Assert.IsFalse(childWriterV1.Contains("MarkStartOfMember(\"Data\")"));
    Assert.IsFalse(childWriterV1.Contains("MarkEndOfMember()"));

    // Adding [WPointerTo("Child.Data")] on ParentContainer updates both ParentContainer (to emit
    // the pointer) and ChildContainer (to track "Data"), while UnrelatedContainer stays Cached /
    // Unchanged (1).
    var sourceV2 = """
                   using schema.binary;
                   using schema.binary.attributes;

                   namespace foo.deps;

                   [BinarySchema]
                   public partial class ChildContainer : IBinarySerializable {
                     [ElementCount(IntegerType.Byte)]
                     public byte[] Data { get; set; } = [];
                   }

                   [BinarySchema]
                   public partial class ParentContainer : IBinarySerializable {
                     public uint Tag { get; set; }

                     [WPointerTo(nameof(Child.Data))]
                     private uint dataPtr_;

                     public ChildContainer Child { get; } = new();
                   }

                   [BinarySchema]
                   public partial class UnrelatedContainer : IBinaryConvertible {
                     public int Count { get; set; }
                   }
                   """;
    var (driver2, compilation2, secondResult) = UpdateSourceAndRunIncremental_(
        driver,
        compilation,
        sourceV2);
    Assert.IsEmpty(secondResult.Diagnostics);

    var childWriterV2 =
        secondResult.Results[0]
                    .GeneratedSources
                    .Single(s => s.HintName == "foo.deps.ChildContainer_0.g.cs")
                    .SourceText
                    .ToString();
    StringAssert.Contains("MarkStartOfMember(\"Data\")", childWriterV2);
    StringAssert.Contains("MarkEndOfMember()", childWriterV2);

    var outputReasonsV2 = secondResult.Results[0]
                                      .TrackedOutputSteps
                                      .SelectMany(kvp => kvp.Value)
                                      .SelectMany(s => s.Outputs)
                                      .Select(o => o.Reason)
                                      .ToArray();
    Assert.AreEqual(
        2,
        outputReasonsV2.Count(r => r == IncrementalStepRunReason.Modified));
    Assert.AreEqual(
        1,
        outputReasonsV2.Count(r => r is IncrementalStepRunReason.Cached
                                     or IncrementalStepRunReason.Unchanged));

    // Removing the cross-container pointer reverts ChildContainer and ParentContainer without
    // invalidating UnrelatedContainer.
    var (_, _, thirdResult) = UpdateSourceAndRunIncremental_(
        driver2,
        compilation2,
        sourceV1);
    Assert.IsEmpty(thirdResult.Diagnostics);
    var childWriterV3 =
        thirdResult.Results[0]
                   .GeneratedSources
                   .Single(s => s.HintName == "foo.deps.ChildContainer_0.g.cs")
                   .SourceText
                   .ToString();
    Assert.IsFalse(childWriterV3.Contains("MarkStartOfMember(\"Data\")"));
  }

  [Test]
  public void TestBinarySchemaDiagnosticLocationSurvivesEquatablePipeline() {
    var source = """
                 using schema.binary;

                 namespace foo.diag;

                 [BinarySchema]
                 public class NonPartialSchema : IBinaryConvertible {
                   public byte Value { get; set; }
                 }
                 """;
    var (_, _, result) = CreateAndRunIncremental_(
        source,
        path: "DiagFile.cs",
        generators: new BinarySchemaGenerator());
    Assert.AreEqual(1, result.Diagnostics.Length);
    var diag = result.Diagnostics[0];
    Assert.AreEqual("DiagFile.cs", diag.Location.GetLineSpan().Path);
    Assert.AreEqual(LocationKind.ExternalFile, diag.Location.Kind);
    Assert.Greater(diag.Location.GetLineSpan().StartLinePosition.Line, 0);
  }

  [Test]
  public void TestEnclosingNonPartialOuterTypeReportsWrappingRule() {
    var (_, _, nonPartialOuterResult) = CreateAndRunIncremental_(
        """
        using schema.binary;

        namespace foo.diag;

        public class Outer {
          [BinarySchema]
          public partial class Inner : IBinaryConvertible {
            public byte Value { get; set; }
          }
        }
        """,
        generators: new BinarySchemaGenerator());
    BinarySchemaTestUtil.AssertDiagnostics(
        nonPartialOuterResult.Diagnostics,
        GeneratedSchemaTypeMustBePartialValidator
            .WRAPPING_TYPE_MUST_BE_PARTIAL_RULE.DiagnosticDescriptor);
    StringAssert.Contains("Outer", nonPartialOuterResult.Diagnostics[0].GetMessage());

    var (_, _, partialOuterResult) = CreateAndRunIncremental_(
        """
        using schema.binary;

        namespace foo.diag;

        public partial class Outer {
          [BinarySchema]
          public class Inner : IBinaryConvertible {
            public byte Value { get; set; }
          }
        }
        """,
        generators: new BinarySchemaGenerator());
    BinarySchemaTestUtil.AssertDiagnostics(
        partialOuterResult.Diagnostics,
        GeneratedSchemaTypeMustBePartialValidator
            .SCHEMA_TYPE_MUST_BE_PARTIAL_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestNestedTypesInsideGenericOuterTypesHaveDistinctHintNames() {
    var result = RunGenerators_(
        """
        using schema.binary;

        namespace foo.nested;

        public partial class Outer<T> {
          [BinarySchema]
          public partial class Inner : IBinaryConvertible {
            public byte Value { get; set; }
          }
        }

        public partial class Outer<T1, T2> {
          [BinarySchema]
          public partial class Inner : IBinaryConvertible {
            public ushort Value { get; set; }
          }
        }
        """,
        new BinarySchemaGenerator());

    Assert.IsEmpty(result.Diagnostics);
    var hintNames = result.Results
                          .SelectMany(r => r.GeneratedSources)
                          .Select(s => s.HintName)
                          .ToArray();
    CollectionAssert.AreEquivalent(
        new[] {
            "foo.nested.Outer_1.Inner_0.g.cs",
            "foo.nested.Outer_2.Inner_0.g.cs",
        },
        hintNames);
  }

  [Test]
  public void TestProtectedInternalAndPrivateProtectedNestedTypesAndKeywords() {
    var result = RunGenerators_(
        """
        using schema.autoInterface;
        using schema.binary;

        namespace foo.access;

        public partial class Enclosing {
          [BinarySchema]
          [GenerateInterface]
          protected internal partial class ProtectedInternalSchema
              : IBinaryConvertible {
            public byte @object { get; set; }
          }

          [BinarySchema]
          private protected partial class PrivateProtectedSchema
              : IBinaryConvertible {
            public ushort @event { get; set; }
          }
        }
        """,
        new BinarySchemaGenerator(),
        new AutoInterfaceTypeGenerator());

    Assert.IsEmpty(result.Diagnostics);
  }

  [Test]
  public void TestReadOnlyKnownStructReportsDiagnosticWhenDeserializable() {
    var (_, _, badResult) = CreateAndRunIncremental_(
        """
        using System.Numerics;
        using schema.binary;

        namespace foo.known;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public Vector3 Anchor { get; } = new(1, 2, 3);
        }
        """,
        generators: new BinarySchemaGenerator());
    BinarySchemaTestUtil.AssertDiagnostics(
        badResult.Diagnostics,
        KnownStructCannotBeReadOnlyValidator
            .READ_ONLY_KNOWN_STRUCT_NOT_SUPPORTED_RULE.DiagnosticDescriptor);

    var (_, _, writeOnlyResult) = CreateAndRunIncremental_(
        """
        using System.Numerics;
        using schema.binary;

        namespace foo.known;

        [BinarySchema]
        public partial class WriteOnlyWrapper : IBinarySerializable {
          public Vector3 Anchor { get; } = new(1, 2, 3);
        }
        """,
        generators: new BinarySchemaGenerator());
    Assert.IsEmpty(writeOnlyResult.Diagnostics);
  }

  [Test]
  public void TestSingleMergedFileCombinesOffsetsReaderWriterAndDeduplicatesUsings() {
    var result = RunGenerators_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.single;

        [BinarySchema]
        public partial class CombinedPacket : IBinaryConvertible {
          [WSequenceByteCountOf(nameof(trailing_))]
          private uint byteLen_;

          [RSequenceByteCount(nameof(byteLen_))]
          public uint[] trailing_ { get; set; } = [];
        }

        [BinarySchema]
        public partial class ReadOnlyPacket : IBinaryDeserializable {
          public byte Value { get; set; }
        }

        [BinarySchema]
        public partial class WriteOnlyPacket : IBinarySerializable {
          public byte Value { get; set; }
        }
        """,
        new BinarySchemaGenerator());

    Assert.IsEmpty(result.Diagnostics);

    var generatedByHint = result.Results
                                .SelectMany(r => r.GeneratedSources)
                                .ToDictionary(s => s.HintName,
                                              s => s.SourceText.ToString());
    CollectionAssert.AreEquivalent(
        new[] {
            "foo.single.CombinedPacket_0.g.cs",
            "foo.single.ReadOnlyPacket_0.g.cs",
            "foo.single.WriteOnlyPacket_0.g.cs",
        },
        generatedByHint.Keys);

    var combined = generatedByHint["foo.single.CombinedPacket_0.g.cs"];
    StringAssert.Contains("/// <remarks>", combined);
    StringAssert.Contains("public void Read(IBinaryReader br)", combined);
    StringAssert.Contains("public void Write(IBinaryWriter bw)", combined);
    // Deduplicated 'using System;' and 'using schema.util.asserts;' appear once.
    Assert.AreEqual(1, combined.Split("using System;\r\n".Replace("\r\n", System.Environment.NewLine)).Length - 1);
    Assert.AreEqual(1, combined.Split("using schema.util.asserts;").Length - 1);

    var readOnly = generatedByHint["foo.single.ReadOnlyPacket_0.g.cs"];
    StringAssert.Contains("public const int SCHEMA_SIZE = 0x1;", readOnly);
    StringAssert.Contains("public void Read(IBinaryReader br)", readOnly);
    StringAssert.DoesNotContain("public void Write(", readOnly);

    var writeOnly = generatedByHint["foo.single.WriteOnlyPacket_0.g.cs"];
    StringAssert.Contains("public const int SCHEMA_SIZE = 0x1;", writeOnly);
    StringAssert.Contains("public void Write(IBinaryWriter bw)", writeOnly);
    StringAssert.DoesNotContain("public void Read(", writeOnly);
  }

  [Test]
  public void TestGraphDiagnosticChangeDoesNotInvalidateIndependentContainerCodegen() {
    var sourceA1 = """
                   using schema.binary;
                   using schema.binary.attributes;

                   namespace foo.isolation;

                   [BinarySchema]
                   public partial class ContainerA : IBinaryConvertible {
                     [WElementCountOf(nameof(Items))]
                     private uint count_;

                     [RElementCount(nameof(count_))]
                     public int[] Items { get; set; } = [];
                   }
                   """;
    var sourceB1 = """
                   using schema.binary;

                   namespace foo.isolation;

                   [BinarySchema]
                   public partial class ContainerB : IBinaryConvertible {
                     public ushort Value { get; set; }
                   }
                   """;
    var treeA1 = CSharpSyntaxTree.ParseText(sourceA1, path: "FileA.cs");
    var treeB1 = CSharpSyntaxTree.ParseText(sourceB1, path: "FileB.cs");
    var comp1 = BinarySchemaTestUtil.Compilation.Clone()
                                    .AddSyntaxTrees(treeA1, treeB1);
    var driver = CreateIncrementalDriver_();
    driver = driver.RunGenerators(comp1);
    var res1 = driver.GetRunResult();
    Assert.IsEmpty(res1.Diagnostics);

    // Introduce a graph diagnostic in FileA (ContainerA misses [WElementCountOf] counterpart or uses bad inject);
    // ContainerB's generated source output must stay Cached / Unchanged!
    var sourceA2 = """
                   using schema.binary;
                   using schema.binary.attributes;

                   namespace foo.isolation;

                   [BinarySchema]
                   public partial class ContainerA : IBinaryConvertible {
                     public uint Count { get; set; }

                     [RElementCount(nameof(Count))]
                     public int[] Items { get; set; } = [];
                   }
                   """;
    var treeA2 = CSharpSyntaxTree.ParseText(sourceA2, path: "FileA.cs");
    var comp2 = comp1.ReplaceSyntaxTree(treeA1, treeA2);
    driver = driver.RunGenerators(comp2);
    var res2 = driver.GetRunResult();
    Assert.IsNotEmpty(res2.Diagnostics);

    // Every generated source for ContainerB remains cached/unchanged across FileA's graph diagnostic change.
    var trackedSources = res2.Results[0].TrackedOutputSteps;
    var containerBSourceChanged =
        res2.Results[0]
            .GeneratedSources
            .Single(s => s.HintName == "foo.isolation.ContainerB_0.g.cs");
    var containerBFirst =
        res1.Results[0]
            .GeneratedSources
            .Single(s => s.HintName == "foo.isolation.ContainerB_0.g.cs");
    Assert.AreEqual(
        containerBFirst.SourceText.ToString(),
        containerBSourceChanged.SourceText.ToString());
    Assert.IsTrue(
        trackedSources.Values
                      .SelectMany(steps => steps)
                      .SelectMany(step => step.Outputs)
                      .Any(o => o.Reason is IncrementalStepRunReason.Cached
                                         or IncrementalStepRunReason.Unchanged));
  }

  [Test]
  public void TestSplitPartialWithoutAttributesOnFirstPartAndMemoryCollectionGraphExtraction() {
    var sourcePart1 = """
                      using schema.binary;
                      using schema.binary.attributes;

                      namespace foo.partialsplit;

                      public partial class SplitHost {
                        public int Header { get; set; }
                      }

                      [BinarySchema]
                      public partial class MemoryItem : IBinaryConvertible {
                        [InjectFromContext]
                        public SplitHost Host { get; private set; } = null!;

                        public byte Tag { get; set; }
                      }
                      """;
    var sourcePart2 = """
                      using System;
                      using schema.binary;
                      using schema.binary.attributes;
                      using schema.util.sequences;

                      namespace foo.partialsplit;

                      [BinarySchema]
                      [ProvideToContext]
                      public partial class SplitHost : IBinaryConvertible {
                        [ElementCount(2)]
                        public Memory<MemoryItem> MemItems { get; set; }

                        [WElementCountOf(nameof(ReadOnlySeq))]
                        private byte roCount_;

                        public CustomReadOnlySeq ReadOnlySeq { get; } = new();
                      }

                      public sealed class CustomReadOnlySeq
                          : IReadOnlySchemaSequence<CustomReadOnlySeq, byte> {
                        public int Count => 0;
                        public byte this[int index] => 0;
                        public System.Collections.Generic.IEnumerator<byte> GetEnumerator()
                          => System.Linq.Enumerable.Empty<byte>().GetEnumerator();
                        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
                          => this.GetEnumerator();
                      }
                      """;
    var tree1 = CSharpSyntaxTree.ParseText(sourcePart1, path: "Part1.cs");
    var tree2 = CSharpSyntaxTree.ParseText(sourcePart2, path: "Part2.cs");
    var compilation = BinarySchemaTestUtil.Compilation.Clone()
                                          .AddSyntaxTrees(tree1, tree2);
    var result = RunBinarySchemaGenerator_(compilation);
    Assert.IsEmpty(result.Diagnostics);

    // Non-injectable Memory<MemoryItem> child missing provider should still report diagnostic.
    var badPart2 = sourcePart2.Replace("[ProvideToContext]\r\n", "")
                              .Replace("[ProvideToContext]\n", "");
    var badComp = compilation.ReplaceSyntaxTree(
        tree2,
        CSharpSyntaxTree.ParseText(badPart2, path: "Part2.cs"));
    var badResult = RunBinarySchemaGenerator_(badComp);
    BinarySchemaTestUtil.AssertDiagnostics(
        badResult.Diagnostics,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestSharedSymbolCachePerCompilationAndGraphShortCircuit() {
    var comp1 = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(
        CSharpSyntaxTree.ParseText(
            """
            using schema.binary;

            namespace foo.cache;

            [BinarySchema]
            public partial class Leaf : IBinaryConvertible {
              public int Id { get; set; }
              public float Value { get; set; }
            }
            """,
            path: "Leaf.cs"));
    var comp2 = comp1.Clone();

    var cache1a = schema.util.symbols.BetterSymbolCache.GetOrCreate(comp1);
    var cache1b = schema.util.symbols.BetterSymbolCache.GetOrCreate(comp1);
    var cache2 = schema.util.symbols.BetterSymbolCache.GetOrCreate(comp2);

    Assert.That(cache1b, Is.SameAs(cache1a));
    Assert.That(cache2, Is.Not.SameAs(cache1a));

    var nodes = validators.GraphValidator.ExtractNodesFromCompilation(comp1);
    Assert.IsNotEmpty(nodes);
    Assert.IsEmpty(validators.GraphValidator.Validate(nodes));

    var result = RunBinarySchemaGenerator_(comp1);
    Assert.IsEmpty(result.Diagnostics);
    Assert.IsTrue(result.GeneratedTrees.Any(t => t.FilePath.EndsWith("Leaf_0.g.cs")));
  }

  [Test]
  public void TestExternalContainerCrossAssemblyTrackingDiagnostic() {
    var externalSource = """
                         using schema.binary;
                         using schema.binary.attributes;

                         namespace ext.lib;

                         [BinarySchema]
                         public partial class UntrackedExternal : IBinaryConvertible {
                           public byte Data { get; set; }
                         }

                         [BinarySchema]
                         [TrackMemberScopes]
                         public partial class TrackedExternal : IBinaryConvertible {
                           public byte Data { get; set; }
                         }
                         """;
    var externalSyntax = CSharpSyntaxTree.ParseText(externalSource, path: "External.cs");
    var externalComp = BinarySchemaTestUtil.Compilation.Clone()
                                             .WithAssemblyName("ExternalSchemaFixture")
                                             .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                                             .AddSyntaxTrees(externalSyntax);
    CSharpGeneratorDriver.Create(new BinarySchemaGenerator())
                         .RunGeneratorsAndUpdateCompilation(
                             externalComp,
                             out var generatedExternalComp,
                             out var extDiags);
    Assert.IsEmpty(extDiags);
    var externalRef = generatedExternalComp.ToMetadataReference();

    var badConsumer = """
                      using schema.binary;
                      using schema.binary.attributes;
                      using ext.lib;

                      namespace consumer;

                      [BinarySchema]
                      public partial class BadParent : IBinaryConvertible {
                        [WPointerTo(nameof(Child.Data))]
                        private uint ptr_;

                        public UntrackedExternal Child { get; } = new();
                      }
                      """;
    var badComp = BinarySchemaTestUtil.Compilation.Clone()
                                        .AddReferences(externalRef)
                                        .AddSyntaxTrees(CSharpSyntaxTree.ParseText(badConsumer, path: "BadConsumer.cs"));
    var badResult = CSharpGeneratorDriver.Create(new BinarySchemaGenerator())
                                         .RunGenerators(badComp)
                                         .GetRunResult();
    BinarySchemaTestUtil.AssertDiagnostics(
        badResult.Diagnostics,
        schema.binary.Rules.ExternalContainerRequiresTrackMemberScopes);

    var goodConsumer = """
                       using schema.binary;
                       using schema.binary.attributes;
                       using ext.lib;

                       namespace consumer;

                       [BinarySchema]
                       public partial class GoodParent : IBinaryConvertible {
                         [WPointerTo(nameof(Child.Data))]
                         private uint ptr_;

                         public TrackedExternal Child { get; } = new();
                       }
                       """;
    var goodComp = BinarySchemaTestUtil.Compilation.Clone()
                                         .AddReferences(externalRef)
                                         .AddSyntaxTrees(CSharpSyntaxTree.ParseText(goodConsumer, path: "GoodConsumer.cs"));
    var goodResult = RunBinarySchemaGenerator_(goodComp);
    Assert.IsEmpty(goodResult.Diagnostics);
  }

  [Test]
  public void TestNarrowedTrackingProviderDoesNotInvalidateTrackedSchemasOnUnrelatedEdit() {
    var srcLeaf = """
                  using schema.binary;

                  namespace foo.narrow;

                  [BinarySchema]
                  public partial class ReadOnlyLeaf : IBinaryDeserializable {
                    public int Id { get; set; }
                  }

                  [BinarySchema]
                  public partial class TrackedTarget : IBinaryConvertible {
                    public uint Value { get; set; }
                  }

                  [BinarySchema]
                  public partial class PointerParent : IBinaryConvertible {
                    [WPointerTo(nameof(Child.Value))]
                    private uint ptr_;

                    public TrackedTarget Child { get; } = new();
                  }
                  """;
    var srcUnrelated = """
                       using schema.binary;

                       namespace foo.narrow;

                       [BinarySchema]
                       public partial class UnrelatedSchema : IBinaryConvertible {
                         public int First { get; set; }
                       }
                       """;

    var treeLeaf = CSharpSyntaxTree.ParseText(srcLeaf, path: "LeafAndParent.cs");
    var treeUnrelated = CSharpSyntaxTree.ParseText(srcUnrelated, path: "Unrelated.cs");
    var comp1 = BinarySchemaTestUtil.Compilation.Clone()
                                      .AddSyntaxTrees(treeLeaf, treeUnrelated);
    var driver = CreateIncrementalDriver_();
    driver = driver.RunGenerators(comp1);
    Assert.IsEmpty(driver.GetRunResult().Diagnostics);

    // Edit Unrelated.cs without changing any [WPointerTo]/scope-tracking edges.
    var editedUnrelated = srcUnrelated.Replace(
        "public int First { get; set; }",
        "public int First { get; set; }\n  public byte Extra { get; set; }");
    (_, _, var editedResult) = UpdateSourceAndRunIncremental_(
        driver,
        comp1,
        editedUnrelated,
        path: "Unrelated.cs");
    Assert.IsEmpty(editedResult.Diagnostics);

    var outputSteps = editedResult.Results[0].TrackedOutputSteps;
    var reasons = outputSteps.SelectMany(kvp => kvp.Value)
                             .SelectMany(s => s.Outputs)
                             .Select(o => o.Reason)
                             .ToArray();
    Assert.AreEqual(1, reasons.Count(r => r == IncrementalStepRunReason.Modified));
    Assert.AreEqual(3, reasons.Count(r => r is IncrementalStepRunReason.Cached
                                            or IncrementalStepRunReason.Unchanged));
  }

  [Test]
  public void TestSizeCacheAndDirectBaseChainTryGetMember() {
    var source = """
                 using schema.binary;

                 namespace foo.lookup;

                 public interface IBaseA { int Alpha { get; } }
                 public interface ISubIface : IBaseA {
                   int Beta { get; }
                   new int Alpha { get; }
                 }

                 public class BaseHolder {
                   private int privateBase_ = 1;
                   protected int inheritedField_ = 2;
                   public int Shadowed = 3;
                 }

                 public class DerivedHolder : BaseHolder, ISubIface {
                   public new int Shadowed = 4;
                   int IBaseA.Alpha => 10;
                   public int Beta => 20;
                   public int Alpha => 30;
                 }

                 [BinarySchema]
                 public partial class FixedVec : IBinaryConvertible {
                   public float X { get; set; }
                   public float Y { get; set; }
                   public float Z { get; set; }
                 }
                 """;
    var tree = CSharpSyntaxTree.ParseText(source, path: "Lookup.cs");
    var comp = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(tree);
    var cache = schema.util.symbols.BetterSymbolCache.GetOrCreate(comp);

    var fixedVecSym = comp.GetTypeByMetadataName("foo.lookup.FixedVec")!;
    Assert.IsTrue(SizeUtil.TryGetSizeOfContainer(fixedVecSym, cache, out var size1));
    Assert.IsTrue(SizeUtil.TryGetSizeOfContainer(fixedVecSym, cache, out var size2));
    Assert.AreEqual(12, size1);
    Assert.AreEqual(12, size2);

    var derivedSym = cache.FromType(comp.GetTypeByMetadataName("foo.lookup.DerivedHolder")!);
    Assert.IsTrue(derivedSym.TryGetMember("Shadowed", out var shadowed));
    Assert.AreEqual("DerivedHolder", shadowed.Symbol.ContainingType.Name);

    Assert.IsTrue(derivedSym.TryGetMember("inheritedField_", out var inherited));
    Assert.AreEqual("BaseHolder", inherited.Symbol.ContainingType.Name);

    Assert.IsFalse(derivedSym.TryGetMember("privateBase_", out _));
    Assert.IsFalse(derivedSym.TryGetMember("NonExistent", out _));

    var ifaceSym = cache.FromType(comp.GetTypeByMetadataName("foo.lookup.ISubIface")!);
    Assert.IsTrue(ifaceSym.TryGetMember("Alpha", out var ifaceAlpha));
    Assert.AreEqual("ISubIface", ifaceAlpha.Symbol.ContainingType.Name);
    Assert.IsTrue(ifaceSym.TryGetMember("Beta", out var ifaceBeta));
    Assert.AreEqual("ISubIface", ifaceBeta.Symbol.ContainingType.Name);
  }

  [Test]
  public void TestGraphDiagnosticLocationUpdatesWhenLinesShift() {
    const string body = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.graphloc;

        [BinarySchema]
        public sealed partial class MissingLabelHost : IBinaryConvertible {
          [WPointerToLabel("Missing")]
          public uint Offset { get; set; }
        }
        """;

    var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
    var driver = CSharpGeneratorDriver.Create(
        new ISourceGenerator[] { new BinarySchemaGenerator().AsSourceGenerator() },
        parseOptions: parseOptions);

    var tree1 = CSharpSyntaxTree.ParseText(body, parseOptions, path: "Test.cs");
    var comp1 = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(tree1);
    driver = (CSharpGeneratorDriver) driver.RunGeneratorsAndUpdateCompilation(
        comp1,
        out _,
        out var diags1);
    var diag1 = diags1.First(d => d.Id == validators.LabelValidator.MISSING_MARK_LABEL_RULE.DiagnosticDescriptor.Id);
    var line1 = diag1.Location.GetLineSpan().StartLinePosition.Line;
    Assert.Greater(line1, 0, $"diag1 kind={diag1.Location.Kind}, path='{diag1.Location.GetLineSpan().Path}', span={diag1.Location.SourceSpan}");

    var tree2 = CSharpSyntaxTree.ParseText("\n\n\n" + body, parseOptions, path: "Test.cs");
    var comp2 = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(tree2);
    driver.RunGeneratorsAndUpdateCompilation(comp2, out _, out var diags2);
    var diag2 = diags2.First(d => d.Id == validators.LabelValidator.MISSING_MARK_LABEL_RULE.DiagnosticDescriptor.Id);
    var line2 = diag2.Location.GetLineSpan().StartLinePosition.Line;

    Assert.AreEqual(line1 + 3, line2);
  }
}