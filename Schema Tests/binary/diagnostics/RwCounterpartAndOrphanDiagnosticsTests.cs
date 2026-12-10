using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.diagnostics;

internal class RwCounterpartAndOrphanDiagnosticsTests {
  [Test]
  public void TestRSequenceLengthWithoutWLengthOfSequenceProducesError() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedReadSeq : IBinaryConvertible {
          private byte count_;

          [RSequenceLength(nameof(count_))]
          public byte[] Items { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestWLengthOfSequenceWithoutRSequenceLengthProducesError() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedWriteSeq : IBinaryConvertible {
          [WLengthOfSequence(nameof(Items))]
          private byte count_;

          [SequenceLength(4)]
          public byte[] Items { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestStringLengthUnpairedInBothDirectionsProducesErrors() {
    var rOnly = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedReadStr : IBinaryConvertible {
          private byte len_;

          [RStringLength(nameof(len_))]
          public string Text { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rOnly.Diagnostics,
        RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor);

    var wOnly = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedWriteStr : IBinaryConvertible {
          [WLengthOfString(nameof(Text))]
          private byte len_;

          [StringLength(4)]
          public string Text { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        wOnly.Diagnostics,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestRAtPositionAndWPointerToMustBePairedAndMatchNullability() {
    var rOnly = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedAtPos : IBinaryConvertible {
          public uint Offset { get; set; }

          [RAtPosition(nameof(Offset))]
          public byte Payload { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rOnly.Diagnostics,
        RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor);

    var wOnly = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitQueueAtEnd("q")]
        public sealed partial class UnpairedPtr : IBinaryConvertible {
          [WPointerTo(nameof(Payload))]
          public uint Offset { get; private set; }

          [WDeferToQueue("q")]
          public byte Payload { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        wOnly.Diagnostics,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor);

    var sequentialPtr = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class SequentialPtr : IBinaryConvertible {
          [WPointerTo(nameof(Payload))]
          public uint Offset { get; private set; }

          public byte Payload { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(sequentialPtr.Diagnostics);

    var mismatchedNull = BinarySchemaTestUtil.ParseFirst(
        """
        #nullable enable
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MismatchedNullPtr : IBinaryConvertible {
          [WPointerToOrNull(nameof(Payload))]
          public uint Offset { get; private set; }

          [RAtPosition(nameof(Offset))]
          [NullTerminated]
          public string? Payload { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        mismatchedNull.Diagnostics,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor,
        RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestRScopedSizeWithoutWSizeOfMemberProducesError() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedScopedSize : IBinaryConvertible {
          public uint BodySize { get; set; }

          [RScopedSize(nameof(BodySize))]
          public Body Payload { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Body : IBinaryConvertible {
          [RUntilEof]
          public byte[] Raw { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestRPointersToElementsOnConvertibleProducesError() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ReadPtrsOnConvertible : IBinaryConvertible {
          [SequenceLength(SchemaIntegerType.BYTE)]
          [RPointersToElements(SchemaIntegerType.UINT32)]
          public byte[] Items { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        RwCounterpartValidator
            .R_POINTERS_TO_ELEMENTS_NOT_ALLOWED_ON_CONVERTIBLE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestExemptionsAndManualMethodAllowedOnConvertible() {
    var parsed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ValidMixedConvertible : IBinaryConvertible {
          public uint Magic { get; private set; }

          [RPosition]
          public long BasePos { get; private set; }

          [WSizeOfStream]
          public uint TotalSize { get; private set; }

          [WSizeOfMember(nameof(FixedTrailer))]
          public byte TrailerSize { get; private set; }

          [RAtPosition(0x10)]
          public uint ConstAtPos { get; set; }

          public uint FixedTrailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class ManualWriteClass : IBinaryConvertible {
          private byte count_;

          [RSequenceLength(nameof(count_))]
          public byte[] Items { get; set; } = [];

          public void Write(IBinaryWriter bw) {
            bw.WriteByte((byte) this.Items.Length);
            bw.WriteBytes(this.Items);
          }
        }
        """);
    Assert.IsEmpty(parsed[0].Diagnostics);
    Assert.IsEmpty(parsed[1].Diagnostics);
  }

  [Test]
  public void TestBinarySchemaAttributesWithoutBinarySchemaAttributeProduceErrors() {
    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [PositionScope]
        public sealed partial class ForgotBinarySchema : IBinaryConvertible {
          [WDeferToQueue("Data")]
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
            .DiagnosticDescriptor,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestNonBinaryAttributesAndSplitPartialDoNotFalsePositive() {
    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.autoInterface;
        using schema.binary;
        using schema.binary.attributes;
        using schema.text;

        namespace foo.bar;

        [GenerateInterface]
        public sealed class PlainService {
          public int Compute() => 42;
        }

        [TextSchema]
        public sealed partial class TextModel {
          [ReadUpTo(',')]
          public string Name { get; set; } = "";
        }
        """);
    Assert.IsEmpty(diags);
  }

  [Test]
  public void TestSplitPartialDoesNotFalsePositiveInGeneratorDriver() {
    var src = """
              using schema.binary;
              using schema.binary.attributes;

              namespace foo.split;

              [BinarySchema]
              public sealed partial class SplitPartial : IBinaryDeserializable {
                public int Offset { get; set; }
              }

              [PositionScope]
              public sealed partial class SplitPartial {
                [RAtPosition(nameof(Offset))]
                public byte Payload { get; set; }
              }
              """;
    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .Clone()
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver
                 .Create(new BinarySchemaGenerator())
                 .RunGenerators(compilation);
    var result = driver.GetRunResult();
    Assert.IsEmpty(result.Diagnostics);
  }

  [Test]
  public void TestGeneratorDriverReportsOrphanAndRwDiagnosticsEndToEnd() {
    var src = """
              using schema.binary;
              using schema.binary.attributes;

              namespace foo.e2e;

              [PositionScope]
              public sealed class MissingAttrOnType {
                [RPosition]
                public long Pos { get; set; }
              }
              """;
    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .Clone()
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver
                 .Create(new BinarySchemaGenerator())
                 .RunGenerators(compilation);
    var result = driver.GetRunResult();
    BinarySchemaTestUtil.AssertDiagnostics(
        result.Diagnostics,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
            .DiagnosticDescriptor,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
            .DiagnosticDescriptor);
  }
}

