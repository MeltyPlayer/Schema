using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace schema.binary.text;

internal class TupleGeneratorTests {
  [Test]
  public void TestStandaloneAndSequenceTupleCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class TupleHost : IBinaryConvertible {
          public (int Count, uint Offset) Pair { get; set; }
          public (int @ref, Vector2 Pos) KeywordAndVec { get; set; }

          [WElementCountOf(nameof(Items))]
          public byte Count { get; private set; }

          [RElementCount(nameof(Count))]
          public (ushort A, ushort B)[] Items { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x15 / 21 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Pair (8 B, (I32 Count, U32 Offset))<br/>
        ///     - 0x08: KeywordAndVec (12 B, (I32 ref, Vector2 Pos))<br/>
        ///     - 0x14: Count (1 B, U8, count -&gt; Items)<br/>
        ///     - 0x15: Items (variable, (U16 A, U16 B)[])<br/>
        /// </remarks>
        public partial class TupleHost;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class TupleHost {
          public void Read(IBinaryReader br) {
            {
              var _t0 = br.ReadInt32();
              var _t1 = br.ReadUInt32();
              this.Pair = (_t0, _t1);
            }
            {
              var _t0 = br.ReadInt32();
              var _t1 = br.ReadVector2();
              this.KeywordAndVec = (_t0, _t1);
            }
            this.Count = br.ReadByte();
            this.Items = SequencesUtil.AllocateOrReuseArray(this.Items, this.Count);
            for (var i = 0; i < this.Items.Length; ++i) {
              var _t0 = br.ReadUInt16();
              var _t1 = br.ReadUInt16();
              this.Items[i] = (_t0, _t1);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class TupleHost {
          public void Write(IBinaryWriter bw) {
            {
              var _tv = this.Pair;
              bw.WriteInt32(_tv.Count);
              bw.WriteUInt32(_tv.Offset);
            }
            {
              var _tv = this.KeywordAndVec;
              bw.WriteInt32(_tv.@ref);
              bw.WriteVector2(_tv.Pos);
            }
            bw.WriteByte((byte) Items.Length);
            foreach (var e in this.Items) {
              {
                var _tv = e;
                bw.WriteUInt16(_tv.A);
                bw.WriteUInt16(_tv.B);
              }
            }
          }
        }

        """);
  }

  [Test]
  public void TestTupleSpanFastPathCodegen() {
    const string src = """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.tuplespan;

        public enum TagKind : ushort { One = 1, Two = 2 }

        [BinarySchema]
        public partial struct ChildWithTuple : IBinaryConvertible {
          public (byte Kind, ushort Id) Header { get; set; }
          public (int @ref, Vector2 Pos) Meta { get; set; }
        }

        [BinarySchema]
        public sealed partial class SpanTupleDoc : IBinaryConvertible {
          public (int A, uint B) ScalarPair { get; set; }
          public ((byte X, short Y) Inner, ushort Flags) NestedScalar { get; set; }
          public (TagKind Tag, Vector2 Pos, ChildWithTuple Child) MixedTuple { get; set; }

          [WHasValue(nameof(OptTuple))]
          [IntegerFormat(IntegerType.Byte)]
          public bool HasOpt { get; private set; }

          [RIf(nameof(HasOpt))]
          public (ushort P, uint Q)? OptTuple { get; set; }

          [ElementCount(2)]
          public (int X, uint Y)[] ArrayItems { get; set; } = [];

          [ElementCount(2)]
          public ImmutableArray<(ushort A, ushort B)> ImmutableItems { get; set; } = [];

          [ElementCount(2)]
          public List<(TagKind K, byte V)> ListItems { get; set; } = [];
        }

        [BinarySchema]
        public sealed partial class ParentWithTupleChild : IBinaryConvertible {
          public (byte A, byte B) Prefix { get; set; }
          public ChildWithTuple Nested { get; set; }
        }

        [BinarySchema]
        public sealed partial record RecordWithSpanTuples(
            (int Count, uint Offset) Pair,
            (byte Tag, Vector2 Pos) Meta) : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class SoaExcludedTupleDoc : IBinaryConvertible {
          [StructOfArrays]
          [ElementCount(3)]
          public (int A, uint B)[] Items { get; set; } = [];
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

    var trees = driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()).ToList();
    var docGen = trees.Single(t => t.Contains("partial class SpanTupleDoc"));
    var childGen = trees.Single(t => t.Contains("partial struct ChildWithTuple"));
    var parentGen = trees.Single(t => t.Contains("partial class ParentWithTupleChild"));
    var recGen = trees.Single(t => t.Contains("partial record RecordWithSpanTuples"));
    var soaGen = trees.Single(t => t.Contains("partial class SoaExcludedTupleDoc"));

    StringAssert.Contains("TryReadFast(ref SchemaSpanReader sr)", docGen);
    StringAssert.Contains("WriteFast(ref SchemaSpanWriter sw)", docGen);
    StringAssert.Contains("TryConsumeSpan(8, out var", docGen);
    StringAssert.Contains("TryConsumeSpan(5, out var", docGen);
    StringAssert.Contains("AllocateSpan(8)", docGen);
    StringAssert.Contains("AllocateSpan(5)", docGen);

    StringAssert.Contains("TryReadFast(ref SchemaSpanReader sr)", childGen);
    StringAssert.Contains("WriteFast(ref SchemaSpanWriter sw)", childGen);
    StringAssert.Contains("TryReadFast(ref SchemaSpanReader sr)", parentGen);
    StringAssert.Contains("WriteFast(ref SchemaSpanWriter sw)", parentGen);
    StringAssert.Contains("TryReadFast(ref SchemaSpanReader sr, out", recGen);
    StringAssert.Contains("FastStaticByteSize => 17;", recGen);

    StringAssert.DoesNotContain("TryReadFast(", soaGen);
    StringAssert.DoesNotContain("WriteFast(", soaGen);
  }
}

