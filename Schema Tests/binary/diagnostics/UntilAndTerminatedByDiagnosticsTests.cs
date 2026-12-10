using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.text;

internal class UntilAndTerminatedByDiagnosticsTests {
  [Test]
  public void TestTerminatedByOnNonString() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        [TerminatedBy(';')]
        public int Value { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        StringAttributesCanOnlyBeUsedOnStringsValidator
            .TERMINATED_BY_CAN_ONLY_BE_USED_ON_STRINGS_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestTerminatedByConflictWithNullTerminated() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        [TerminatedBy(';')]
        [NullTerminated]
        public string Value { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        RequiredStringAttributeValidator
            .STRING_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilOnNonSequence() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        [Until(0)]
        public int Value { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        SequenceAttributesCanOnlyBeUsedOnSequencesValidator
            .UNTIL_CAN_ONLY_BE_USED_ON_SEQUENCES_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilWithSequenceLengthConflict() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        [Until(0)]
        [SequenceLength(3)]
        public int[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        RequiredSequenceAttributeValidator
            .SEQUENCE_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilWithPointersToElementsDisallowed() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryDeserializable {
        [Until(0)]
        [RPointersToElements(SchemaIntegerType.UINT32)]
        public uint[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        PointersToElementsValidator
            .POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilOnConstLengthArray() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        [Until(0)]
        public readonly int[] Values = new int[4];
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UntilValidator
            .UNTIL_NOT_SUPPORTED_ON_READONLY_SEQUENCE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilPredicateNotFound() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryDeserializable {
        [Until("DoesNotExist")]
        public int[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UntilValidator.UNTIL_PREDICATE_NOT_FOUND_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilPredicateBadSignature() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryDeserializable {
        private int IsEnd_(int x) => x;

        [Until(nameof(IsEnd_))]
        public int[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UntilValidator
            .UNTIL_PREDICATE_INVALID_SIGNATURE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilPredicateRequiresTerminatorOnConvertible() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        private static bool IsEnd_(int x) => x == 0;

        [Until(nameof(IsEnd_))]
        public int[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UntilValidator
            .UNTIL_PREDICATE_REQUIRES_TERMINATOR_FOR_WRITE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilTerminatorWithIncludeTerminatorDisallowed() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        private static bool IsEnd_(int x) => x == 0;
        private static int End_ => 0;

        [Until(nameof(IsEnd_), IncludeTerminator = true, Terminator = nameof(End_))]
        public int[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UntilValidator
            .UNTIL_TERMINATOR_NOT_ALLOWED_WITH_INCLUDE_TERMINATOR_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilTerminatorWithConstSentinelDisallowed() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        private static int End_ => 0;

        [Until(0, Terminator = nameof(End_))]
        public int[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UntilValidator
            .UNTIL_TERMINATOR_ONLY_VALID_FOR_PREDICATE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilConstSentinelOutOfRangeAndInvalid() {
    var outOfRange = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        [Until(300)]
        public byte[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        outOfRange.Diagnostics,
        UntilValidator
            .UNTIL_SENTINEL_OUT_OF_RANGE_RULE.DiagnosticDescriptor);

    var invalid = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad2 : IBinaryConvertible {
        [Until(true)]
        public int[] Values { get; set; }
      }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalid.Diagnostics,
        UntilValidator
            .UNTIL_SENTINEL_INVALID_VALUE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestUntilOnISequenceDisallowed() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
      using schema.binary;
      using schema.binary.attributes;
      using schema.util.sequences;

      namespace foo.bar;

      [BinarySchema]
      public partial class Bad : IBinaryConvertible {
        [Until(0)]
        public SequenceImpl<int> Values { get; set; }
      }

      public class SequenceImpl<T> : ISequence<SequenceImpl<T>, T> { }
      """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UntilValidator
            .UNTIL_NOT_SUPPORTED_ON_ISEQUENCE_RULE.DiagnosticDescriptor);
  }
}
