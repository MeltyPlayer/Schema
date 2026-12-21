using System.Linq;

using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.attributes;

internal class StructOfArraysTests {
  [Test]
  public void TestValidStructOfArraysAndGraphTargetTracking() {
    var src = """
              using System;
              using System.Collections.Generic;
              using System.Numerics;
              using schema.binary;
              using schema.binary.attributes;

              namespace foo.bar;

              [BinarySchema]
              public sealed partial class Vertex : IBinaryConvertible {
                public float X { get; set; }
                public ushort U { get; set; }
                public byte Flags { get; set; }
              }

              [BinarySchema]
              public sealed partial record ReadOnlyEntry(float A, ushort B) : IBinaryDeserializable;

              [BinarySchema]
              [GenerateStructOfArrays]
              public partial struct ExportedPair : IBinaryConvertible {
                public uint Id { get; set; }
                public float Weight { get; set; }
              }

              [BinarySchema]
              public sealed partial class Container : IBinaryDeserializable {
                [StructOfArrays]
                [ElementCount(4)]
                public Vertex[] Vertices { get; set; } = [];

                [StructOfArrays]
                [RUntilEof]
                public ReadOnlyEntry[] ReadOnlyEntries { get; set; } = [];

                [StructOfArrays]
                [ElementCount(3)]
                public Vector3[] Vectors { get; set; } = [];

                [StructOfArrays]
                [ElementCount(2)]
                public List<ExportedPair> Pairs { get; } = [];
              }
              """;

    var parsed = BinarySchemaTestUtil.ParseAll(src);
    foreach (var entry in parsed) {
      Assert.IsEmpty(entry.Diagnostics, $"Unexpected diagnostics on {entry.Type.Name}");
    }

    Assert.IsTrue(parsed[0].IsStructOfArraysTarget);
    Assert.IsTrue(parsed[1].IsStructOfArraysTarget);
    Assert.IsTrue(parsed[2].IsStructOfArraysTarget);
    Assert.IsFalse(parsed[3].IsStructOfArraysTarget);

    var compilation = BinarySchemaTestUtil.Compilation.Clone()
        .AddSyntaxTrees(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(src));
    var graphNodes = GraphValidator.ExtractNodesFromCompilation(compilation);
    var trackedKeys = GraphValidator.GetScopeTrackedTypeKeys(graphNodes);
    Assert.That(trackedKeys, Does.Contain("soa:global::foo.bar.Vertex"));
    Assert.That(trackedKeys, Does.Contain("soa:global::foo.bar.ReadOnlyEntry"));
    Assert.That(trackedKeys, Does.Contain("soa:global::foo.bar.ExportedPair"));
  }

  [Test]
  public void TestStructOfArraysOffsetsRemarksIncludeSoa() {
    var (actualOffsets, _, _) = BinarySchemaTestUtil.GenerateAll(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MeshHeader : IBinaryConvertible {
          [StructOfArrays]
          [ElementCount(4)]
          public Vector3[] Positions { get; set; } = [];
        }
        """);
    Assert.AreEqual(
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x30 (48 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Positions (48 B, Vector3[4], SoA)<br/>
        /// </remarks>
        public partial class MeshHeader {
          public const int SCHEMA_SIZE = 0x30;
        }

        """.ReplaceLineEndings(),
        actualOffsets.ReplaceLineEndings());
  }

  [Test]
  public void TestStructOfArraysDisallowedTargetsAndModifiersDiagnostics() {
    var nonSeq = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadNonSeq : IBinaryDeserializable {
          [StructOfArrays]
          public int Scalar { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonSeq.Diagnostics,
        StructOfArraysValidator.SOA_REQUIRES_SEQUENCE_RULE.DiagnosticDescriptor);

    var multiDim = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Elem : IBinaryConvertible { public int A { get; set; } }

        [BinarySchema]
        public sealed partial class BadMultiDim : IBinaryDeserializable {
          [StructOfArrays]
          public Elem[,] Grid { get; } = new Elem[2, 2];
        }
        """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        multiDim.Diagnostics,
        StructOfArraysValidator.SOA_REQUIRES_SEQUENCE_RULE.DiagnosticDescriptor);

    var nullableElem = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Elem : IBinaryConvertible { public int A { get; set; } }

        [BinarySchema]
        public sealed partial class BadNullable : IBinaryDeserializable {
          [StructOfArrays]
          [ElementCount(2)]
          public Elem?[] Items { get; set; } = [];
        }
        """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        nullableElem.Diagnostics,
        StructOfArraysValidator.SOA_NULLABLE_ELEMENT_NOT_SUPPORTED_RULE.DiagnosticDescriptor);

    var guidElem = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadGuid : IBinaryDeserializable {
          [StructOfArrays]
          [ElementCount(2)]
          public Guid[] Ids { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        guidElem.Diagnostics,
        StructOfArraysValidator.SOA_ELEMENT_UNSUPPORTED_RULE.DiagnosticDescriptor);

    var bitFieldElem = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte)]
        public partial struct Flags : IBinaryConvertible {
          [Bits(4)] public partial byte Lo { get; set; }
          [Bits(4)] public partial byte Hi { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadBitField : IBinaryDeserializable {
          [StructOfArrays]
          [ElementCount(2)]
          public Flags[] Entries { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bitFieldElem.Diagnostics,
        StructOfArraysValidator.SOA_ELEMENT_UNSUPPORTED_RULE.DiagnosticDescriptor);

    var incompatibleMod = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Elem : IBinaryConvertible { public int A { get; set; } }

        [BinarySchema]
        public sealed partial class BadAlign : IBinaryDeserializable {
          [StructOfArrays]
          [ElementCount(2)]
          [ElementAlignStart(4)]
          public Elem[] Entries { get; set; } = [];
        }
        """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        incompatibleMod.Diagnostics,
        StructOfArraysValidator.SOA_INCOMPATIBLE_SEQUENCE_MODIFIER_RULE.DiagnosticDescriptor);

    var alignedUntilEof = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ElemWithPlanePad : IBinaryConvertible {
          public byte A { get; set; }
          [AlignStart(4)]
          public int B { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadUntilEofStride : IBinaryDeserializable {
          [StructOfArrays]
          [RUntilEof]
          public ElemWithPlanePad[] Entries { get; set; } = [];
        }
        """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        alignedUntilEof.Diagnostics,
        StructOfArraysValidator.SOA_VARIABLE_LENGTH_REQUIRES_KNOWN_STRIDE_RULE.DiagnosticDescriptor);

    var privateInheritedBase = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BaseElem : IBinaryConvertible {
          private byte hidden_;
        }

        [BinarySchema]
        public sealed partial class DerivedElem : BaseElem {
          public ushort Visible { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadInheritance : IBinaryDeserializable {
          [StructOfArrays]
          [ElementCount(2)]
          public DerivedElem[] Items { get; set; } = [];
        }
        """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        privateInheritedBase.Diagnostics,
        StructOfArraysValidator.SOA_ELEMENT_UNSUPPORTED_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestStructOfArraysMutableCodegenAndKnownStructCodegen() {
    var src = """
              using System.Numerics;
              using schema.binary;
              using schema.binary.attributes;

              namespace foo.bar;

              [BinarySchema]
              public sealed partial class Vertex : IBinaryConvertible {
                public ushort A { get; set; }
                [AlignStart(4)]
                public byte B { get; set; }
              }

              [BinarySchema]
              public sealed partial class MeshContainer : IBinaryConvertible {
                [StructOfArrays]
                [ElementCount(2)]
                public Vertex[] Vertices { get; set; } = [];

                [StructOfArrays]
                [ElementCount(2)]
                public Vector2[] Uvs { get; set; } = [];

                [StructOfArrays]
                [ColumnMajor]
                [ElementCount(1)]
                public Matrix3x2[] Transforms { get; set; } = [];
              }
              """;

    var files = BinarySchemaTestUtil.GenerateFiles(src);
    Assert.AreEqual(2, files.Count);

    var vertexFile = files[0];
    StringAssert.Contains("internal static void ReadStructOfArrays(IBinaryReader br, Span<global::foo.bar.Vertex> items)", vertexFile);
    StringAssert.Contains("internal static void WriteStructOfArrays(IBinaryWriter bw, ReadOnlySpan<global::foo.bar.Vertex> items)", vertexFile);
    StringAssert.Contains("br.Align(4);", vertexFile);
    StringAssert.Contains("bw.Align(4);", vertexFile);

    var meshFile = files[1];
    StringAssert.Contains("Vertex.ReadStructOfArrays(br, this.Vertices.AsSpan());", meshFile);
    StringAssert.Contains("Vertex.WriteStructOfArrays(bw, this.Vertices.AsSpan());", meshFile);
    StringAssert.Contains("_soaSpan[_i].X = br.ReadSingle();", meshFile);
    StringAssert.Contains("_soaSpan[_i].Y = br.ReadSingle();", meshFile);
    // Column-major Matrix3x2 writes M11, M21, M31 before M12
    var m11Idx = meshFile.IndexOf("bw.WriteSingle(_soaSpan[_i].M11);", System.StringComparison.Ordinal);
    var m21Idx = meshFile.IndexOf("bw.WriteSingle(_soaSpan[_i].M21);", System.StringComparison.Ordinal);
    var m12Idx = meshFile.IndexOf("bw.WriteSingle(_soaSpan[_i].M12);", System.StringComparison.Ordinal);
    Assert.Greater(m11Idx, 0);
    Assert.Greater(m21Idx, m11Idx);
    Assert.Greater(m12Idx, m21Idx);
  }

  [Test]
  public void TestStructOfArraysReadNewRecordAndInitCodegen() {
    var src = """
              using schema.binary;
              using schema.binary.attributes;

              namespace foo.bar;

              [BinarySchema]
              public sealed partial record ReadOnlyEntry(
                  ushort Tag,
                  [property: IntegerFormat(IntegerType.Byte)] bool HasExtra,
                  [property: RIf(nameof(HasExtra))] uint? Extra) : IBinaryConvertible;

              [BinarySchema]
              public sealed partial class InitContainer : IBinaryConvertible {
                [WElementCountOf(nameof(Entries))]
                public byte EntryCount { get; private set; }

                [StructOfArrays]
                [RElementCount(nameof(EntryCount))]
                public ReadOnlyEntry[] Entries { get; init; } = [];
              }
              """;

    var files = BinarySchemaTestUtil.GenerateFiles(src);
    Assert.AreEqual(2, files.Count);

    var recFile = files[0];
    StringAssert.Contains("internal static void ReadStructOfArraysNew(IBinaryReader br, Span<global::foo.bar.ReadOnlyEntry> items)", recFile);
    StringAssert.Contains("internal static void WriteStructOfArrays(IBinaryWriter bw, ReadOnlySpan<global::foo.bar.ReadOnlyEntry> items)", recFile);
    StringAssert.Contains("var _soa_Tag = new ushort[items.Length];", recFile);
    StringAssert.Contains("br.ReadUInt16s(_soa_Tag.AsSpan());", recFile);
    StringAssert.Contains("if (_soa_HasExtra[_i])", recFile);
    StringAssert.Contains("items[_i] = new global::foo.bar.ReadOnlyEntry(_soa_Tag[_i], _soa_HasExtra[_i], _soa_Extra[_i]);", recFile);

    var contFile = files[1];
    StringAssert.Contains("ReadOnlyEntry.ReadStructOfArraysNew(br, _m_Entries.AsSpan());", contFile);
    StringAssert.Contains("ReadOnlyEntry.WriteStructOfArrays(bw, this.Entries.AsSpan());", contFile);
    StringAssert.DoesNotContain("TryReadFast", contFile);
    StringAssert.DoesNotContain("WriteFast", contFile);
  }

  [Test]
  public void TestStructOfArraysTupleCodegen() {
    var src = """
              using System.Numerics;
              using schema.binary;
              using schema.binary.attributes;

              namespace foo.bar;

              [BinarySchema]
              public sealed partial class SubBlock : IBinaryConvertible {
                public ushort A { get; set; }
                public byte B { get; set; }
              }

              [BinarySchema]
              public sealed partial class TupleSoaContainer : IBinaryConvertible {
                [StructOfArrays]
                [ElementCount(25)]
                public (int Count, uint Offset)[] Blocks { get; set; } = [];

                [StructOfArrays]
                [RUntilEof]
                public (Vector2 Uv, SubBlock Meta)[] Records { get; set; } = [];
              }
              """;

    var files = BinarySchemaTestUtil.GenerateFiles(src);
    Assert.AreEqual(2, files.Count);

    var contFile = files[1];
    StringAssert.DoesNotContain("TryReadFast", contFile);
    StringAssert.DoesNotContain("WriteFast", contFile);
    StringAssert.Contains("_soaSpan[_soaOff + _j].Count = _soaBatch[_j];", contFile);
    StringAssert.Contains("_soaSpan[_soaOff + _j].Offset = _soaBatch[_j];", contFile);
    StringAssert.Contains("_soaSpan[_soaOff + _j].Uv.X = _soaBatch[_j];", contFile);
    StringAssert.Contains("_soaSpan[_soaOff + _j].Uv.Y = _soaBatch[_j];", contFile);
    StringAssert.Contains("SubBlock.ReadStructOfArrays(br, _soaSub.AsSpan());", contFile);
    StringAssert.Contains("SubBlock.WriteStructOfArrays(bw, _soaSub.AsSpan());", contFile);
  }
}
