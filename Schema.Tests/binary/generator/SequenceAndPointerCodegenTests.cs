using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace schema.binary.generator;

internal sealed class SequenceAndPointerCodegenTests {
  private static string CompileWithGenerators_(string source) {
    var syntaxTree = CSharpSyntaxTree.ParseText(source);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver.Create(
        new BinarySchemaGenerator().AsSourceGenerator(),
        new schema.binary.bitfield.BitFieldGenerator().AsSourceGenerator());
    driver.RunGeneratorsAndUpdateCompilation(
        compilation,
        out var outputCompilation,
        out var genDiagnostics);
    Assert.IsEmpty(genDiagnostics);
    var compileErrors = outputCompilation.GetDiagnostics()
        .Where(d => d.Severity == DiagnosticSeverity.Error)
        .ToArray();
    Assert.IsEmpty(compileErrors);
    return string.Join(
        "\n",
        outputCompilation.SyntaxTrees.Skip(1).Select(t => t.ToString()));
  }

  [Test]
  public void TestUntilSentinelScopedToNextAndParallelPointerVariantsCodegen() {
    var generated = CompileWithGenerators_(
        """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.seq;

        public enum ItemKind : byte {
          End = 255,
          Alpha = 1,
          Beta = 2,
        }

        [BinarySchema]
        public sealed partial class SubBlock : IBinaryConvertible {
          [RUntilEof]
          public byte[] Payload { get; set; } = [];
        }

        [BinarySchema]
        public partial struct KnownItem : IBinaryConvertible {
          public ushort A { get; set; }
          public ushort B { get; set; }
        }

        [BinarySchema]
        [BasePositionScope]
        public sealed partial class UntilAndScopedSequencesPacket : IBinaryConvertible {
          [UntilSentinel(-1.5f)]
          public float[] FloatItems { get; set; } = [];

          [UntilSentinel(float.NaN, IncludeTerminator = true)]
          public ImmutableArray<float> NanTerminated { get; set; } = [];

          [UntilSentinel(99.5)]
          public ReadOnlyMemory<double> DoubleItems { get; set; }

          [UntilSentinel(true)]
          [IntegerFormat(IntegerType.Byte)]
          public List<bool> BoolItems { get; } = [];

          [UntilSentinel('\0')]
          public char[] CharItems { get; set; } = [];

          [UntilSentinel(ItemKind.End, IncludeTerminator = true)]
          [IntegerFormat(IntegerType.Byte)]
          public ItemKind[] KindItems { get; set; } = [];

          public byte DynamicStopByte => 0xFE;

          private bool IsStopByte_(byte b) => b == 0xFE;

          [UntilPredicate(nameof(IsStopByte_), Terminator = nameof(DynamicStopByte))]
          public byte[] PredicateBytes { get; set; } = [];

          public uint BasePosMark;
          public uint TotalSizeVal;

          [Ignore]
          public uint[] Offsets { get; } = new uint[3];

          [Ignore]
          public uint[] SiblingOffsets { get; } = new uint[2];

          [RPosition]
          public long ReadOrigin { get; set; }

          [ElementCount(3)]
          [RScopedToNextOffset(
              nameof(Offsets),
              EndOffset = nameof(TotalSizeVal),
              IncludedHeaderBytes = 4,
              BytesPerUnit = 2,
              SkipZero = true,
              SiblingOffsets = new[] { nameof(SiblingOffsets) })]
          public SubBlock?[] ScopedBlocks { get; set; } = [];
        }

        [BinarySchema]
        [BasePositionScope]
        public sealed partial class ParallelPointerReadVariantsPacket : IBinaryDeserializable {
          public uint BaseAnchor;

          public uint[] PtrArr { get; } = new uint[2];

          [ElementCount(2)]
          [RAtPointerOrNull(
              nameof(PtrArr),
              0,
              Base = nameof(BaseAnchor),
              BytesPerUnit = 2,
              AddressMask = 0xFFFFFFFEu,
              PointerOrigin = 4,
              OffsetBias = 8)]
          public SubBlock?[] Blocks { get; set; } = [];

          [ElementCount(2)]
          [RPointersToElementsOrNull(
              IntegerType.UInt32,
              0,
              Base = nameof(BaseAnchor),
              BytesPerUnit = 2,
              AddressMask = 0xFFFFFFFEu,
              PointerOrigin = 4,
              OffsetBias = 8)]
          public SubBlock?[] PointersBlocks { get; set; } = [];
        }

        [BinarySchema]
        [BasePositionScope]
        public sealed partial class ParallelPointerVariantsPacket : IBinaryConvertible {
          public uint BaseAnchor;

          [WStringByteCountOf(nameof(Names))]
          [IntegerFormat(IntegerType.Byte)]
          public byte[] NameLengths { get; } = new byte[2];

          [WElementCountOf(nameof(Groups))]
          [IntegerFormat(IntegerType.Byte)]
          public byte[] GroupCounts { get; } = new byte[2];

          [WSequenceByteCountOf(nameof(FlatBytes))]
          [IntegerFormat(IntegerType.UInt16)]
          public ushort FlatByteCount { get; private set; }

          [WPointerToOrNull(
              nameof(Blocks),
              0,
              Base = nameof(BaseAnchor),
              BytesPerUnit = 2,
              PointerOrigin = 4,
              OffsetBias = 8)]
          public uint[] PtrArr { get; } = new uint[2];

          [WPointerToOrNull(nameof(ImmBlocks), -1, SelfRelative = true)]
          public int[] SelfRelPtrs { get; } = new int[2];

          [ElementCount(2)]
          [RStringByteCount(nameof(NameLengths))]
          [StringEncoding(TextEncoding.Utf8)]
          public string[] Names { get; set; } = new string[2];

          [InnerRElementCount(nameof(GroupCounts))]
          public ushort[][] Groups { get; set; } = new ushort[2][];

          [RSequenceByteCount(nameof(FlatByteCount))]
          public uint[] FlatBytes { get; set; } = [];

          [ElementCount(2)]
          [RAtPointerOrNull(
              nameof(PtrArr),
              0,
              Base = nameof(BaseAnchor),
              BytesPerUnit = 2,
              PointerOrigin = 4,
              OffsetBias = 8)]
          public SubBlock?[] Blocks { get; set; } = [];

          [ElementCount(2)]
          [RAtPointerOrNull(nameof(SelfRelPtrs), -1, SelfRelative = true)]
          public ImmutableArray<SubBlock?> ImmBlocks { get; set; } = [];

          [ElementCount(2)]
          [PointersToElementsOrNull(
              IntegerType.UInt32,
              0,
              SelfRelative = true,
              BytesPerUnit = 2,
              PointerOrigin = 4,
              OffsetBias = 8)]
          public SubBlock?[] DirectPtrBlocks { get; set; } = [];
        }
        """);

    StringAssert.Contains("float.IsNaN", generated);
    StringAssert.Contains("BeginScopedRead", generated);
    StringAssert.Contains("MoveToImmutableArray", generated);
  }

  [Test]
  public void TestJaggedMultiDimAndReadOnlySequencesCodegen() {
    var generated = CompileWithGenerators_(
        """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.jagged;

        [BinarySchema]
        public partial struct SmallPair : IBinaryConvertible {
          public ushort Left { get; set; }
          public ushort Right { get; set; }
        }

        [BinarySchema]
        public sealed partial class JaggedReadOnlyHost : IBinaryDeserializable {
          [IntegerFormat(IntegerType.Byte)]
          public byte[] ByteLens { get; } = new byte[2];

          [ElementCount(2)]
          [InnerRUntilEof]
          public byte[][] JaggedEofRows { get; set; } = [];

          [InnerRSequenceByteCount(nameof(ByteLens))]
          public uint[][] JaggedByteCountRows { get; set; } = [];
        }

        [BinarySchema]
        public sealed partial class MatrixAndJaggedPacket : IBinaryConvertible {
          public ushort[,] Matrix2D { get; } = new ushort[2, 3];

          [ElementCount(2)]
          [ColumnMajor]
          public Matrix4x4[] ColMatrices { get; set; } = new Matrix4x4[2];

          [ElementCount(2)]
          [InnerUntilSentinel((byte) 0xFF)]
          public List<List<byte>> SentinelRows { get; } = [];

          [InnerElementCount(IntegerType.Byte)]
          public List<ushort>[] JaggedLists { get; } = [[], []];

          [ElementCount(2)]
          [InnerElementCount(IntegerType.Byte)]
          public char[][] JaggedChars { get; set; } = [];

          public byte[][] PreallocJagged { get; } = [new byte[2], new byte[3]];

          [ElementAlignStart(4)]
          [ElementAlignEnd(4)]
          public ImmutableArray<uint> ReadOnlyImmUints { get; } = ImmutableArray.Create(1u, 2u);

          public ReadOnlyMemory<SmallPair> ReadOnlyMemPairs { get; } = new[] {
              new SmallPair { Left = 1, Right = 2 },
              new SmallPair { Left = 3, Right = 4 },
          };

          [CharCount(4)]
          public string[] ReadOnlyStrings { get; } = ["ABCD", "EFGH"];

          [ElementCount(2)]
          public ImmutableArray<SmallPair> ImmPairs { get; set; } = [];
        }
        """);

    StringAssert.Contains("MoveToImmutableArray", generated);
    StringAssert.Contains("Matrix2D", generated);
    StringAssert.Contains("WriteMatrix4x4sTransposed", generated);
  }

  [Test]
  public void TestUntilSentinelAndSequenceDiagnostics() {
    var outOfRangeByteDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;
        namespace foo.diag;
        [BinarySchema]
        public partial class OutOfRangeSentinel {
          [UntilSentinel(300)]
          public byte[] Bytes { get; set; } = [];
        }
        """);
    Assert.IsNotEmpty(outOfRangeByteDiags);

    var badTypeDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;
        namespace foo.diag;
        [BinarySchema]
        public partial class BadSentinelType {
          [UntilSentinel("nope")]
          public uint[] Nums { get; set; } = [];
        }
        """);
    Assert.IsNotEmpty(badTypeDiags);

    var badColMajorDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;
        namespace foo.diag;
        [BinarySchema]
        public partial class BadColumnMajor {
          [ColumnMajor]
          [ElementCount(4)]
          public float[] Flat { get; set; } = [];
        }
        """);
    Assert.IsNotEmpty(badColMajorDiags);

    var badMultiDimDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;
        namespace foo.diag;
        [BinarySchema]
        public partial class BadMultiDim {
          [ElementCount(4)]
          public ushort[,] Grid { get; set; } = new ushort[2, 2];
        }
        """);
    Assert.IsNotEmpty(badMultiDimDiags);
  }

  [Test]
  public void TestSharedReferenceSequencesAndReadNewRecordsCodegen() {
    var generated = CompileWithGenerators_(
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.shared;

        [BinarySchema]
        public sealed partial class SharedObj : IBinaryConvertible {
          public uint Id { get; set; }
        }

        [BinarySchema]
        public sealed partial record ReadNewRec(ushort Code) : IBinaryConvertible<ReadNewRec>;

        [BinarySchema]
        [TrackMemberScopes]
        public sealed partial class SharedHost : IBinaryConvertible {
          [SharedReference]
          [PointersToElements(IntegerType.UInt32)]
          [ElementCount(2)]
          public SharedObj[] SharedObjs { get; set; } = [];

          [SharedReference]
          [PointersToElements(IntegerType.UInt32)]
          [ElementCount(2)]
          [NullTerminated]
          public string[] SharedStrings { get; set; } = [];

          [SharedReference]
          [PointersToElements(IntegerType.UInt32)]
          [ElementCount(2)]
          public ReadNewRec[] SharedRecords { get; set; } = [];
        }
        """);

    StringAssert.Contains("TryGetShared<", generated);
    StringAssert.Contains("ReadNew(", generated);
  }
}
