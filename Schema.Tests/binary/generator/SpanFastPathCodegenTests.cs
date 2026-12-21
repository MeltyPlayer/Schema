using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;


namespace schema.binary.generator;

internal sealed class SpanFastPathCodegenTests {
  [Test]
  public void TestSpanFastPathScalarStructSequenceIfAndReadNewShapes() {
    const string src = """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.span;

        public enum MyFlag : ushort { A = 1, B = 2 }

        [BitFieldSchema<ushort>(BitOrder.LsbFirst)]
        public partial struct FlagsBits : IBinaryConvertible {
          [Bits(4)] public partial byte Low { get; set; }
          [Bits(12)] public partial ushort High { get; set; }
        }

        [BitFieldSchema<ushort>(BitOrder.MsbFirst)]
        [Endianness(Endianness.BigEndian)]
        public partial struct BigEndianBits : IBinaryConvertible {
          [Bits(8)] public partial byte Hi { get; set; }
          [Bits(8)] public partial byte Lo { get; set; }
        }

        [BinarySchema]
        public partial struct UniformStruct : IBinaryConvertible {
          public ushort X { get; set; }
          public ushort Y { get; set; }
        }

        [BinarySchema]
        public partial struct MixedStruct : IBinaryConvertible {
          public uint A { get; set; }
          public byte B { get; set; }
        }

        [BinarySchema]
        public sealed partial class ChildClass : IBinaryConvertible {
          public int Id { get; set; }
        }

        [BinarySchema]
        [Magic("FAST")]
        [Endianness(Endianness.LittleEndian)]
        public sealed partial class ScalarAndKnownSpanDoc : IBinaryConvertible {
          [PadStart(2)]
          [AlignStart(4)]
          public byte Flag { get; set; }
          public sbyte SignedByte { get; set; }

          [IntegerFormat(IntegerType.UInt16)]
          public bool WideBool { get; set; }

          [IntegerFormat(IntegerType.UInt32)]
          public MyFlag WideEnum { get; set; }

          public FlagsBits PackedBits { get; set; }
          public Vector2 Vec2 { get; set; }

          [NullTerminated]
          public string Name { get; set; } = "";

          [StringByteCount(8)]
          public string FixedStr { get; set; } = "";

          [If(IntegerType.Byte)]
          public ChildClass? OptChild { get; set; }

          public UniformStruct DirectStruct { get; set; }

          [PadEnd(2)]
          [AlignEnd(4)]
          public byte EndByte { get; set; }
        }

        [BinarySchema]
        public sealed partial class FixedEndianAndBulkSeqDoc : IBinaryConvertible {
          [ElementCount(2)]
          public BigEndianBits[] FixedEndianArr { get; set; } = new BigEndianBits[2];

          [ElementCount(2)]
          public MixedStruct[] MixedArr { get; set; } = new MixedStruct[2];

          [ElementCount(2)]
          public UniformStruct[] UniformArr { get; set; } = new UniformStruct[2];

          [ElementCount(2)]
          public Vector2[] KnownArr { get; set; } = new Vector2[2];

          [ElementCount(2)]
          public ChildClass[] ChildArr { get; set; } = new ChildClass[2];
        }

        [BinarySchema]
        public sealed partial class CollectionsSpanDoc : IBinaryConvertible {
          [ElementCount(2)]
          [IntegerFormat(IntegerType.Int32)]
          public MyFlag[] WideEnumArr { get; set; } = new MyFlag[2];

          [ElementCount(2)]
          public ImmutableArray<ushort> ImmShorts { get; set; }

          [ElementCount(2)]
          public ReadOnlyMemory<byte> RomBytes { get; set; }

          [ElementCount(2)]
          public List<UniformStruct> StructList { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class StringSeqSpanDoc : IBinaryConvertible {
          [ElementCount(2)]
          [InnerNullTerminated]
          public string[] NtStrArr { get; set; } = new string[2];

          [RUntilEof]
          public byte[] TailBytes { get; set; } = [];
        }

        [BinarySchema]
        public partial record ReadNewSpanRecord(
            ushort Width,
            [property: RPosition] long RecordedOffset,
            [property: RIfNotEof] byte? OptionalTail) : IBinaryDeserializable<ReadNewSpanRecord>;
        """;

    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver.Create(
        new BinarySchemaGenerator().AsSourceGenerator(),
        new schema.binary.bitfield.BitFieldGenerator().AsSourceGenerator());
    driver = (CSharpGeneratorDriver) driver.RunGeneratorsAndUpdateCompilation(
        compilation,
        out var outputCompilation,
        out var genDiagnostics);
    var compileErrors = outputCompilation.GetDiagnostics()
        .Where(d => d.Severity == DiagnosticSeverity.Error);
    Assert.IsEmpty(genDiagnostics.Concat(compileErrors).ToList());

    var trees = driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()).ToList();
    var scalarGen = trees.Single(t => t.Contains("partial class ScalarAndKnownSpanDoc"));
    var bulkGen = trees.Single(t => t.Contains("partial class FixedEndianAndBulkSeqDoc"));
    var collGen = trees.Single(t => t.Contains("partial class CollectionsSpanDoc"));
    var recGen = trees.Single(t => t.Contains("partial record ReadNewSpanRecord"));

    StringAssert.Contains("TryReadFast(ref SchemaSpanReader sr)", scalarGen);
    StringAssert.Contains("WriteFast(ref SchemaSpanWriter sw)", scalarGen);
    StringAssert.Contains("TryReadFixedEndianUnmanagedStructs", bulkGen);
    StringAssert.Contains("WriteFixedEndianUnmanagedStructs", bulkGen);
    StringAssert.Contains("TryReadFast(ref SchemaSpanReader sr)", collGen);
    StringAssert.Contains("TryReadFast(ref SchemaSpanReader sr, out", recGen);
  }
}
