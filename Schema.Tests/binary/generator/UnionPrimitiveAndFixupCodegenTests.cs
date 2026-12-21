using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace schema.binary.generator;

internal sealed class UnionPrimitiveAndFixupCodegenTests {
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
  public void TestSwitchOnSwitchOnElementsAndConstUnionCodegen() {
    var generated = CompileWithGenerators_(
        """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.union;

        public enum TagEnum : byte {
          One = 1,
          Two = 2,
          None = 255,
        }

        [BinarySchema]
        public sealed partial class CaseA : IBinaryConvertible {
          public uint Value { get; set; }
        }

        [BinarySchema]
        public sealed partial record CaseRecord(ushort Left, ushort Right) : IBinaryConvertible<CaseRecord>;

        [BinarySchema]
        public sealed partial class UnionHostPacket : IBinaryConvertible {
          public TagEnum Kind { get; set; }

          [SwitchOn(nameof(Kind))]
          [SwitchCase(TagEnum.One, typeof(CaseA))]
          [SwitchCase(TagEnum.Two, typeof(CaseRecord))]
          [SwitchCase(TagEnum.None, null)]
          public object? Payload { get; set; }

          [CharCount(4)]
          public string StrTag { get; set; } = "NONE";

          [SwitchOn(nameof(StrTag))]
          [SwitchCase("INT ", typeof(int))]
          [SwitchCase("TEXT", typeof(string))]
          [CharCount(4)]
          [SwitchDefault(null)]
          public object? InlinePayload { get; set; }

          public byte ElemTag { get; set; }

          [SwitchOn(nameof(ElemTag))]
          [SwitchCase((byte) 1, typeof(CaseA))]
          [SwitchDefault(typeof(CaseRecord))]
          public object DefaultedPayload { get; set; } = new CaseA { Value = 42 };

          [SwitchOnElements(IntegerType.Byte, EndTag = (byte) 0xFF)]
          [SwitchCase((byte) 1, typeof(CaseA))]
          [SwitchCase((byte) 2, null)]
          public List<object?> InlineElements { get; } = [];

          [SwitchOnElements<string>(SizeType = IntegerType.UInt32, IncludedHeaderBytes = 8, TagCharCount = 4, EndTag = "STOP", EndTagIncludesSize = true)]
          [SwitchCase("CASE", typeof(CaseA))]
          public ImmutableArray<CaseA> StringTaggedElements { get; set; } = [];

          [ElementCount(IntegerType.Byte)]
          [SwitchOnElements(IntegerType.UInt16)]
          [SwitchCase((ushort) 1, typeof(CaseRecord))]
          public ReadOnlyMemory<CaseRecord> MemElements { get; set; }
        }
        """);

    StringAssert.Contains("switch (this.Kind)", generated);
    StringAssert.Contains("Unsupported inline switch tag", generated);
    StringAssert.Contains("BeginScopedRead", generated);
  }

  [Test]
  public void TestPrimitiveFormatsKnownStructsAndConstantFixupsCodegen() {
    var generated = CompileWithGenerators_(
        """
        using System;
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.prim;

        [BinarySchema]
        public sealed partial class SpecialPrimitivesPacket : IBinaryConvertible {
          [FixedPoint(1, 7, 8)]
          public float MutableFixed { get; set; }

          [FixedPoint(1, 15, 16)]
          public double ReadOnlyFixed { get; } = 1.5;

          [If(IntegerType.Byte)]
          [FixedPoint(0, 8, 8)]
          public float? NullableFixed { get; set; }

          [IntegerFormat(IntegerType.Byte)]
          public IntegerType DynamicFmt { get; set; } = IntegerType.UInt16;

          [IntegerFormat(nameof(DynamicFmt))]
          public uint DynamicInt { get; set; }

          [NumberFormat(NumberType.ULeb128)]
          public ulong Uleb { get; set; }

          [NumberFormat(NumberType.SLeb128)]
          public long Sleb { get; set; }

          [NumberFormat(NumberType.Vlq)]
          public ulong VlqVal { get; set; }

          [NumberFormat(NumberType.ZigZag32)]
          public int Zz32 { get; set; }

          [NumberFormat(NumberType.ZigZag64)]
          public long Zz64 { get; set; }

          [NumberFormat(NumberType.UNorm8)]
          public float Unorm8 { get; set; }

          [NumberFormat(NumberType.SNorm16)]
          public double Snorm16 { get; set; }

          public decimal DecVal { get; set; }
          public Half HalfVal { get; set; }

          [ColumnMajor]
          public Matrix4x4 ColMat { get; set; }

          public Matrix3x2 Mat32 { get; set; }
          public Vector2 Vec2 { get; set; }
          public Vector3 Vec3 { get; set; }
          public Vector4 Vec4 { get; set; }
          public Quaternion Quat { get; set; }
        }

        [BinarySchema]
        public sealed partial class WriteOnlyKnownStructPacket : IBinarySerializable {
          public Guid ConstGuid { get; } = Guid.Empty;
        }

        [BinarySchema]
        [BasePositionScope]
        public sealed partial class ConstantFixupVariantsPacket : IBinaryConvertible {
          [WSizeOfBasePositionScope]
          public uint ScopeSize { get; private set; }

          [WSizeOfStream]
          public uint StreamSize { get; private set; }

          [WPointerTo(nameof(AfterHeader), SelfRelative = true, OffsetBias = 4, BytesPerUnit = 2)]
          public uint RelPtr { get; private set; }

          [WPointerTo(nameof(AfterHeader), Base = nameof(BaseAnchor), SubtractBase = 2)]
          public uint BasedPtr { get; private set; }

          [Ignore]
          public uint SkippedField { get; set; }

          public uint BaseAnchor { get; set; }
          public ushort ConstantReadOnly { get; } = 0x1234;
          public uint AfterHeader { get; set; }

          [If(IntegerType.Byte)]
          public byte? OptionalFlag { get; set; }

          [WPointerTo(nameof(Tail))]
          public uint AfterOptionalPtr { get; private set; }

          public ushort Tail { get; set; }
        }
        """);

    StringAssert.Contains("WriteULeb128", generated);
    StringAssert.Contains("Matrix4x4.Transpose", generated);
    StringAssert.Contains("WriteSizeOfBasePositionScope", generated);
    StringAssert.Contains("WriteGuid", generated);
  }

  [Test]
  public void TestUnionParserDiagnostics() {
    var missingTagMemberDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;
        namespace foo.udiag;
        [BinarySchema]
        public partial class MissingTagUnion {
          [SwitchOn("DoesNotExist")]
          [SwitchCase(1, typeof(int))]
          public object? Payload { get; set; }
        }
        """);
    Assert.IsNotEmpty(missingTagMemberDiags);

    var duplicateCaseDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;
        namespace foo.udiag;
        [BinarySchema]
        public partial class DuplicateAndMissingCaseUnion {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase((byte) 1, typeof(int))]
          [SwitchCase((byte) 1, typeof(uint))]
          [SwitchCase((byte) 2, null)]
          [SwitchCase((byte) 3, null)]
          public object? Payload { get; set; }
        }
        """);
    Assert.IsNotEmpty(duplicateCaseDiags);
  }
}
