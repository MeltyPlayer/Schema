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

          [RElementCount(nameof(count_))]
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
          [WElementCountOf(nameof(Items))]
          private byte count_;

          [ElementCount(4)]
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

          [RCharCount(nameof(len_))]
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
          [WCharCountOf(nameof(Text))]
          private byte len_;

          [CharCount(4)]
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

          [RAtPointer(nameof(Offset))]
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
        [WEmitDeferredAtEnd("q")]
        public sealed partial class UnpairedPtr : IBinaryConvertible {
          [WPointerTo(nameof(Payload))]
          public uint Offset { get; private set; }

          [WDeferTo("q")]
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

          [RAtPointer(nameof(Offset))]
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
          [ElementCount(IntegerType.Byte)]
          [RPointersToElements(IntegerType.UInt32)]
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

          [RAtPointer(0x10)]
          public uint ConstAtPos { get; set; }

          public uint FixedTrailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class ManualWriteClass : IBinaryConvertible {
          private byte count_;

          [RElementCount(nameof(count_))]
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

        [BasePositionScope]
        public sealed partial class ForgotBinarySchema : IBinaryConvertible {
          [WDeferTo("Data")]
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

        namespace foo.bar;

        [GenerateInterface]
        public sealed class PlainService {
          public int Compute() => 42;
        }

        [System.Serializable]
        public sealed partial class PlainNonSchemaModel {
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

              [BasePositionScope]
              public sealed partial class SplitPartial {
                [RAtPointer(nameof(Offset))]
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

              [BasePositionScope]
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

  [Test]
  public void TestNonSchemaBaseClassInheritedBySchemaSubtypeIsExempt() {
    var containers = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public class BaseEntity {
          [IntegerFormat(IntegerType.Byte)]
          public bool Flag { get; set; }
        }

        [BinarySchema]
        public partial class DerivedEntity : BaseEntity, IBinaryConvertible {
          public byte Value { get; set; }
        }
        """);
    foreach (var c in containers) {
      Assert.IsEmpty(c.Diagnostics);
    }
  }

  [Test]
  public void TestRwCounterpartSkipsManualBinaryConvertibleTarget() {
    var containers = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Wrapper : IBinaryConvertible {
          [WSizeOfMember(nameof(Manual))]
          private uint manualSize_;

          public ManualChild Manual { get; } = new();
        }

        public sealed class ManualChild : IBinaryConvertible {
          public void Read(IBinaryReader br) { }
          public void Write(IBinaryWriter bw) { }
        }
        """);
    foreach (var c in containers) {
      Assert.IsEmpty(c.Diagnostics);
    }
  }

  [Test]
  public void TestStringBindingDiagnosticsFireCleanlyWithoutCrash() {
    var wrongWLengthTarget = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadWLengthStr : IBinarySerializable {
          [WCharCountOf(nameof(Number))]
          private byte len_;

          public int Number { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        wrongWLengthTarget.Diagnostics,
        WLengthOfMustPointToTheCorrectTypeValidator
            .WLENGTH_OF_STRING_MUST_POINT_TO_A_STRING_RULE
            .DiagnosticDescriptor);

    var rStrOnInt = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadRStr : IBinaryDeserializable {
          private byte len_;

          [RCharCount(nameof(len_))]
          public int NotAString { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rStrOnInt.Diagnostics,
        StringAttributesCanOnlyBeUsedOnStringsValidator
            .RSTRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE
            .DiagnosticDescriptor);

    var ignoredAttr = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class IgnoredWithMismatch : IBinaryConvertible {
          [Ignore]
          [RPosition]
          public int IgnoredPos { get; set; }
        }
        """);
    Assert.IsEmpty(ignoredAttr.Diagnostics);
  }

  [Test]
  public void TestRByteLengthWithoutWByteLengthOfProducesError() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedByteLength : IBinaryConvertible {
          public uint TableBytes { get; private set; }

          [RSequenceByteCount(nameof(TableBytes))]
          public uint[] Values { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestWHasValueRequiresRIfWhileRIfDoesNotRequireWHasValue() {
    var wHasValueWithoutRIf = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnpairedWHasValue : IBinaryConvertible {
          [WHasValue(nameof(Extra))]
          public byte HasExtra { get; private set; }

          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        wHasValueWithoutRIf.Diagnostics,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor);

    var validCombinations = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class PairedAndOneSidedConditionals : IBinaryConvertible {
          [WHasValue(nameof(Paired))]
          [IntegerFormat(IntegerType.Byte)]
          public bool HasPaired { get; private set; }

          [IntegerFormat(IntegerType.Byte)]
          public bool SkipFlag { get; private set; }
          public uint ModeFlags { get; private set; }
          public ushort Version { get; private set; }

          [RIf(nameof(HasPaired))]
          public int? Paired { get; set; }

          [RIfNot(nameof(SkipFlag))]
          public int? WhenNotSkipped { get; set; }

          [RIfFlag(nameof(ModeFlags), 0x4u)]
          public short? WhenFlagSet { get; set; }

          [RIf(nameof(Version), IfCompare.GreaterOrEqual, 2)]
          public uint? SinceV2 { get; set; }
        }
        """);
    Assert.IsEmpty(validCombinations.Diagnostics);
  }

  [Test]
  public void TestWIsNullAndFlagPropagationCounterpartValidation() {
    var polarityMismatchIsNullWithRIf = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MismatchedIsNull : IBinaryConvertible {
          [WIsNull(nameof(Extra))]
          [IntegerFormat(IntegerType.Byte)]
          public bool OmitExtra { get; private set; }

          [RIf(nameof(OmitExtra))]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        polarityMismatchIsNullWithRIf.Diagnostics,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor);

    var polarityMismatchFlagWithNotFlag = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MismatchedFlagPolarity : IBinaryConvertible {
          [WHasValueFlag((byte) 1, nameof(Extra))]
          public byte Flags { get; private set; }

          [RIfNotFlag(nameof(Flags), (byte) 1)]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        polarityMismatchFlagWithNotFlag.Diagnostics,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor);

    var validAllSlice4Counterparts = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ValidSlice4Counterparts : IBinaryConvertible {
          [WIsNull(nameof(WhenNotOmitted))]
          [IntegerFormat(IntegerType.Byte)]
          public bool OmitValue { get; private set; }

          [WHasValueFlag((byte) 1, nameof(WhenFlagSet))]
          [WIsNullFlag((byte) 2, nameof(WhenFlagClear))]
          public byte Flags { get; private set; }

          public byte StandaloneFlags { get; private set; }

          [RIfNot(nameof(OmitValue))]
          public int? WhenNotOmitted { get; set; }

          [RIfFlag(nameof(Flags), (byte) 1)]
          public short? WhenFlagSet { get; set; }

          [RIfNotFlag(nameof(Flags), (byte) 2)]
          public short? WhenFlagClear { get; set; }

          [RIfNotFlag(nameof(StandaloneFlags), (byte) 4)]
          public uint? WhenStandaloneClear { get; set; }

          [RIfRemainingBytesAtLeast(4)]
          public uint? OptionalTail { get; set; }
        }
        """);
    Assert.IsEmpty(validAllSlice4Counterparts.Diagnostics);
  }

  [Test]
  public void TestAbstractNonSchemaBaseAndBitFieldOrphanValidation() {
    var abstractBaseDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public abstract class AbstractSchemaHelper {
          [IntegerFormat(IntegerType.Byte)]
          public bool Flag { get; set; }
        }
        """);
    Assert.IsEmpty(abstractBaseDiags);

    var bitFieldOrphanDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial struct NotABitField {
          [Bits(3)]
          public byte Field { get; set; }
        }

        [BitFieldSchema(IntegerType.Byte)]
        public partial struct BitFieldWithBinaryAttr {
          [Bits(4)]
          public byte A { get; set; }

          [RPosition]
          public long BadPos { get; set; }

          [RLogic]
          public void BadMethod(IBinaryReader br) { }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bitFieldOrphanDiags,
        BitFieldValidator
            .BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE
            .DiagnosticDescriptor,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_NOT_ALLOWED_ON_BITFIELD_RULE
            .DiagnosticDescriptor,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_NOT_ALLOWED_ON_BITFIELD_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestBitsAndBitFieldMutualExclusionInBypassedLocations() {
    var skippedAndStaticInSchema = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ContextObj : IBinaryConvertible {
          public byte V { get; set; }
        }

        [BinarySchema]
        public partial class ParentProvider : IBinaryConvertible {
          [ProvideToContext]
          public ContextObj Provided { get; } = new();
          public SchemaWithBadBits Inner { get; } = new();
        }

        [BinarySchema]
        public partial class SchemaWithBadBits : IBinaryConvertible {
          [Ignore]
          [Bits(2)]
          public byte IgnoredBits { get; set; }

          [InjectFromContext]
          [Bits(2)]
          public ContextObj InjectedBits { get; set; }

          [Bits(2)]
          public static byte StaticBits { get; set; }
        }

        public abstract class AbstractBaseWithBits {
          [Bits(3)]
          public byte AbstractBits { get; set; }
        }

        public class InheritedBaseWithBits {
          [IntegerFormat(IntegerType.Byte)]
          public bool Flag { get; set; }

          [Bits(3)]
          public byte BaseBits { get; set; }
        }

        [BinarySchema]
        public partial class DerivedSchema : InheritedBaseWithBits {
          public byte Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        skippedAndStaticInSchema,
        InjectValidator.INJECT_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE.DiagnosticDescriptor,
        BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor,
        BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor,
        BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor,
        BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor,
        BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor);

    var staticBitsInBitField = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte)]
        public partial struct StaticBitsStruct {
          [Bits(8)]
          public partial byte Value { get; set; }

          [Bits(4)]
          public static byte BadStaticBits { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        staticBitsInBitField.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_MEMBER_MUST_BE_PARTIAL_PROPERTY_RULE.DiagnosticDescriptor);

    var combinedAndBomDriver = CSharpGeneratorDriver.Create(
        new BinarySchemaGenerator(),
        new schema.binary.bitfield.BitFieldGenerator());
    var compilation = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(
        CSharpSyntaxTree.ParseText(
            """
            using schema.binary;
            using schema.binary.attributes;

            namespace foo.bar;

            [BinarySchema]
            [BitFieldSchema(IntegerType.Byte)]
            public partial struct CombinedStruct : IBinaryConvertible {
              [Bits(8)]
              public partial byte Value { get; set; }
            }

            [BitFieldSchema(IntegerType.Byte)]
            [BomEndianness(0xFEFF)]
            public partial struct BomBitField {
              [Bits(8)]
              public partial byte Value { get; set; }
            }
            """));
    var runResult = combinedAndBomDriver.RunGenerators(compilation).GetRunResult();
    BinarySchemaTestUtil.AssertDiagnostics(
        runResult.Diagnostics,
        BitFieldValidator.BITFIELD_CANNOT_COMBINE_WITH_BINARY_SCHEMA_RULE.DiagnosticDescriptor,
        EndiannessValidator.BITFIELD_REQUIRES_STATIC_ENDIANNESS_RULE.DiagnosticDescriptor);
    Assert.IsEmpty(runResult.GeneratedTrees);
  }

  [Test]
  public void TestWChecksumAndWStringByteCountOfValidatorEdgeCases() {
    var badType = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NonIntChecksum : IBinaryConvertible {
          [WChecksum(nameof(Compute), nameof(Value))]
          public float Bad { get; private set; }
          public uint Value { get; set; }
          private static ulong Compute(System.ReadOnlySpan<byte> bytes) => 0;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badType.Diagnostics,
        WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator
            .WCHECKSUM_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
            .DiagnosticDescriptor);

    var varLenChecksum = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class VarLenChecksum : IBinaryConvertible {
          [IntegerFormat(IntegerType.ULeb128)]
          [WChecksum(nameof(Compute), nameof(Value))]
          public uint Bad { get; private set; }
          public uint Value { get; set; }
          private static ulong Compute(System.ReadOnlySpan<byte> bytes) => 0;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        varLenChecksum.Diagnostics,
        ScalingAndByteLengthValidator
            .VARIABLE_LENGTH_INTEGER_NOT_SUPPORTED_FOR_PATCH_OR_POINTER_RULE
            .DiagnosticDescriptor);

    var condWrite = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class CondComputedWrite : IBinaryConvertible {
          [RIfNotEof]
          [WChecksum(nameof(Compute), nameof(Value))]
          public uint? BadChecksum { get; private set; }

          public uint Value { get; set; }
          private static ulong Compute(System.ReadOnlySpan<byte> bytes) => 0;
        }
        """);
    Assert.IsTrue(condWrite.Diagnostics.Any(d =>
        d.Id == ConditionalAttributeValidator
            .CONDITIONAL_CANNOT_COMBINE_WITH_WRITE_ATTRIBUTE_RULE
            .DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestAccessChainThroughNonSchemaTypeReportsRule() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class PlainIntermediate {
          public uint BaseOffset;
        }

        [BinarySchema]
        public sealed partial class OuterSchema : IBinaryConvertible {
          public PlainIntermediate Header { get; } = new();

          [ElementCount(IntegerType.Byte)]
          [PointersToElements(IntegerType.UInt32, Base = nameof(Header.BaseOffset))]
          public int[] Values { get; set; } = [];
        }
        """);

    Assert.IsTrue(parsed.Diagnostics.Any(d =>
        d.Id == Rules.AllMembersInChainMustUseSchema.Id));
  }

  [Test]
  public void TestSlice2ValidatorEdgeCaseDiagnostics() {
    var listOffsets = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadOffsetsHost : IBinaryConvertible {
          public byte Count { get; set; }

          [RElementCount(nameof(Count))]
          public HashSet<uint> Offsets { get; } = [];

          [RElementCount(nameof(Count))]
          [RScopedToNextOffset(nameof(Offsets))]
          public byte[][] Items { get; set; } = [];
        }
        """);
    Assert.IsTrue(listOffsets.Any(d =>
        d.Id == ScopedToNextOffsetValidator
            .SCOPED_TO_NEXT_OFFSET_INVALID_OFFSETS_MEMBER_RULE
            .DiagnosticDescriptor.Id));

    var roVecGeneric = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Numerics;
        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class GenericReadOnlyVec : IBinaryConvertible<GenericReadOnlyVec> {
          public Vector3 Anchor { get; } = new(1, 2, 3);
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        roVecGeneric,
        KnownStructCannotBeReadOnlyValidator
            .READ_ONLY_KNOWN_STRUCT_NOT_SUPPORTED_RULE
            .DiagnosticDescriptor);

    var uint24Tag = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UInt24SwitchHost : IBinaryConvertible {
          [WElementCountOf(nameof(Values))]
          public byte Count { get; private set; }

          [RElementCount(nameof(Count))]
          [SwitchOnElements(IntegerType.UInt24)]
          [SwitchCase(16777216u, typeof(int))]
          public int[] Values { get; set; } = [];
        }
        """);
    Assert.IsTrue(uint24Tag.Any(d =>
        d.Id == UnionValidator.UNION_CASE_TAG_OUT_OF_RANGE_RULE.DiagnosticDescriptor.Id));

    var int64Range = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Int64PrecisionRangeHost : IBinaryConvertible {
          [ValidateRange(9007199254740993L, 9007199254740992L)]
          public long Value { get; set; }
        }
        """);
    Assert.IsTrue(int64Range.Any(d =>
        d.Id == ExtensionFeatureValidators.VALIDATE_RANGE_INVALID_RULE.DiagnosticDescriptor.Id));

    var fakeConverter = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IBinaryConverter<T> { }
        public sealed class FakeConv : IBinaryConverter<int> { }

        [BinarySchema]
        public sealed partial class FakeConvHost : IBinaryConvertible {
          [BinaryConverter<FakeConv>]
          public int Value { get; set; }
        }
        """);
    Assert.IsTrue(fakeConverter.Any(d =>
        d.Id == ExtensionFeatureValidators.BINARY_CONVERTER_INVALID_TYPE_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestBooleanWithoutAltFormat() {
    var structure = BinarySchemaTestUtil.ParseFirst(
        """
        namespace foo.bar {
          [BinarySchema]
          public partial class BooleanWrapper {
            public bool field;
          }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        RequiredIntegerFormatAttributeValidator.BOOLEAN_NEEDS_INTEGER_FORMAT_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestRAtPointerWithKeyedWritePointerCounterpartParity() {
    var valid = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("main")]
        [WEmitDeferredAtEnd("opt")]
        public sealed partial class ValidKeyedCounterpart : IBinaryConvertible {
          [WPointerToLabel("body")]
          public uint BodyPtr { get; private set; }

          [WPointerToDeferredOrNull("opt", NullWhenEmpty = true, NullValue = 0)]
          public uint OptPtr { get; private set; }

          [WMarkLabel("body")]
          [RAtPointer(nameof(BodyPtr))]
          [WDeferTo("main")]
          public uint Body { get; set; }

          [RAtPointerOrNull(nameof(OptPtr), NullValue = 0)]
          [NullTerminated]
          [WDeferTo("opt")]
          public string? Opt { get; set; }
        }
        """);
    Assert.IsEmpty(valid.Diagnostics);

    var mismatchedNullability = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MismatchedNullability : IBinaryConvertible {
          [WPointerToLabelOrNull("body", NullValue = 0)]
          public uint BodyPtr { get; private set; }

          [WMarkLabel("body")]
          [RAtPointer(nameof(BodyPtr))]
          public uint Body { get; set; }
        }
        """);
    Assert.IsTrue(mismatchedNullability.Diagnostics.Any(d =>
        d.Id == RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestNewBugFixValidationDiagnosticsDoNotCrash() {
    // 1. Method reference in attribute target reports SymbolException instead of SwitchExpressionException/NRE
    var methodTarget = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MethodTarget : IBinaryDeserializable {
          public int GetLen() => 4;

          [RElementCount(nameof(GetLen))]
          public byte[] Data { get; set; } = [];
        }
        """);
    Assert.IsTrue(methodTarget.Diagnostics.Any(d => d.Id == Rules.SymbolException.Id));

    // 2. [FixedPoint] SignBits > 1 reports NotSupported
    var badFixedPt = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadFpSign : IBinaryConvertible {
          [FixedPoint(2, 6, 8)]
          public float Val { get; set; }
        }
        """);
    Assert.IsTrue(badFixedPt.Diagnostics.Any(d => d.Id == Rules.NotSupported.Id));

    // 3. Invalid [SwitchOn] tag type with [SwitchDefault] only reports SWITCH_ON_INVALID_TAG_TYPE_RULE
    var badSwitchTag = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadSwitchTagHost : IBinaryDeserializable {
          public Vector2 BadTag { get; set; }

          [SwitchOn(nameof(BadTag))]
          [SwitchDefault(typeof(int))]
          public int Payload { get; set; }
        }
        """);
    Assert.IsTrue(badSwitchTag.Diagnostics.Any(d =>
        d.Id == UnionValidator.SWITCH_ON_INVALID_TAG_TYPE_RULE.DiagnosticDescriptor.Id));

    // 4. [BitFieldSchema] with required property reports BITFIELD_REQUIRED_MEMBER_NOT_SUPPORTED_RULE
    var badBitFieldParsed = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema<uint>]
        public partial struct BadReqBits : IBinaryConvertible {
          [Bits(32)]
          public required partial uint Flags { get; set; }
        }
        """);
    Assert.IsTrue(badBitFieldParsed.DiagnosticModels.Any(d =>
        d.Descriptor.Id == BitFieldValidator.BITFIELD_REQUIRED_MEMBER_NOT_SUPPORTED_RULE.DiagnosticDescriptor.Id));

    // 5. Private [Assert] / [WChecksum] method is rejected cleanly
    var privAssert = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public class BaseAssertHost {
          private static bool Check(int x) => x > 0;
        }

        [BinarySchema]
        public partial class DerivedBadAssert : BaseAssertHost, IBinaryDeserializable {
          [Assert(nameof(Check))]
          public int Value { get; set; }
        }
        """);
    Assert.IsTrue(privAssert.Diagnostics.Any(d =>
        d.Id == ExtensionFeatureValidators.ASSERT_INVALID_METHOD_RULE.DiagnosticDescriptor.Id));

    // 6. Ignored dynamic [Endianness] target on ReadNew record reports single diagnostic
    var badDynEnd = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial record BadDynEndRec(int Value) : IBinaryDeserializable<BadDynEndRec> {
          [Ignore] public bool IsBig => true;
          [Endianness(nameof(IsBig))] public int Value { get; init; } = Value;
        }
        """);
    Assert.IsTrue(badDynEnd.Diagnostics.Any(d =>
        d.Id == EndiannessValidator.DYNAMIC_ENDIANNESS_INVALID_TARGET_RULE.DiagnosticDescriptor.Id));

    // 7. Getter-only fixed array without length attribute on ReadNew type reports READ_NEW_READONLY_FIXED_ARRAY_RULE
    var badReadOnlyArr = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadReadOnlyArrDoc(int header) : IBinaryDeserializable<BadReadOnlyArrDoc> {
          public int Header { get; } = header;
          public int[] FixedArr { get; } = new int[2];
        }
        """);
    Assert.IsTrue(badReadOnlyArr.Diagnostics.Any(d =>
        d.Id == ExtensionFeatureValidators.READ_NEW_READONLY_FIXED_ARRAY_RULE.DiagnosticDescriptor.Id));
  }
}

