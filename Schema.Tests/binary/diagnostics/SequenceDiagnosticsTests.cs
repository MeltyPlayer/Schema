using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.diagnostics;

internal class SequenceDiagnosticsTests {
  [Test]
  public void TestFailsIfOutOfOrder() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryDeserializable {
                                                        [RElementCount(nameof(Count))]
                                                        public int[] Field { get; set; }
                                                    
                                                        public int Count { get; set; }
                                                      }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        Rules.DependentMustComeAfterSource,
        Rules.SourceMustBePrivate);
  }

  [Test]
  public void TestAllowsSkippedOutOfOrder() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [RElementCount(nameof(Count))]
                                                        public int[] Field { get; set; }
                                                    
                                                        [Ignore]
                                                        public int Count { get; set; }
                                                      }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics);
  }

  [Test]
  public void TestAllowsSequenceAttributesOnISequence() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;
                                                    using schema.util.sequences;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [ElementCount(IntegerType.UInt32)]
                                                        public SequenceImpl<int> Field1 { get; set; }
                                                    
                                                        [RElementCount(nameof(Count))]
                                                        public SequenceImpl<int> Field2 { get; set; }
                                                    
                                                        [Ignore]
                                                        public int Count { get; set; }
                                                      }
                                                    
                                                      public class SequenceImpl<T> : ISchemaSequence<SequenceImpl<T>, T> { 
                                                      }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics);
  }

  [Test]
  public void TestAllowsSequenceAttributesOnTupledISequence() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;
                                                    using schema.util.sequences;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [ElementCount(IntegerType.UInt32)]
                                                        public SequenceImpl<int, int> Field1 { get; set; }
                                                    
                                                        [RElementCount(nameof(Count))]
                                                        public SequenceImpl<int, int> Field2 { get; set; }
                                                    
                                                        [Ignore]
                                                        public int Count { get; set; }
                                                      }
                                                    
                                                      public class SequenceImpl<T1, T2> : ISchemaSequence<SequenceImpl<(T1 First, T2 Second)>, (T1 First, T2 Second)> { 
                                                      }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics);
  }

  [Test]
  public void TestAllowsOutOfOrderParentOrIndex() {
    var structure = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Root : IBinaryConvertible {
          [Ignore]
          public byte ExpectedLen { get; set; }
        }

        [BinarySchema]
        public partial class ChildItem : IBinaryDeserializable, IChildOf<Root>, IIndexed {
          [RElementCount(nameof(Parent.ExpectedLen))]
          public byte[] Data { get; set; } = [];

          [Ignore]
          public Root Parent { get; set; } = null!;

          [Ignore]
          public int Index { get; set; }
        }
        """);
    // Ensure AccessChainUtil allows Parent even when declared after Data.
    var all = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Root : IBinaryDeserializable {
          [Ignore]
          public byte ExpectedLen { get; set; }
        }

        [BinarySchema]
        public partial class ChildItem : IBinaryDeserializable, IChildOf<Root>, IIndexed {
          [RElementCount(nameof(Parent.ExpectedLen))]
          public byte[] Data { get; set; } = [];

          public Root Parent { get; set; } = null!;
          public int Index { get; set; }
        }
        """);
    Assert.IsEmpty(all[1].Diagnostics);
  }

  [Test]
  public void TestByteLengthAndBytesPerUnitDiagnostics() {
    var zeroBpu = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ZeroBpu : IBinaryDeserializable {
          public uint Ptr { get; set; }

          [RAtPointer(nameof(Ptr), BytesPerUnit = 0)]
          public uint Target { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        zeroBpu.Diagnostics,
        ScalingAndByteLengthValidator.BYTES_PER_UNIT_MUST_BE_POSITIVE_RULE.DiagnosticDescriptor);

    var constScopedBpu = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadConstScoped : IBinaryDeserializable {
          [ScopedSize(8, IncludedHeaderBytes = 4)]
          public Inner Bad { get; } = new();

          [BinarySchema]
          public partial class Inner : IBinaryDeserializable {
            public int A { get; set; }
          }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        constScopedBpu.Diagnostics,
        ScalingAndByteLengthValidator.SCOPED_SIZE_CONST_CANNOT_SCALE_OR_BIAS_RULE.DiagnosticDescriptor);

    var nonFixedByteLength = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadByteLengthSeq : IBinaryDeserializable {
          [SequenceByteCount(IntegerType.UInt32)]
          public VariableElem[] Items { get; set; } = [];
        }

        [BinarySchema]
        public partial class VariableElem : IBinaryDeserializable {
          [NullTerminated]
          public string Name { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonFixedByteLength.Diagnostics,
        ScalingAndByteLengthValidator.BYTE_LENGTH_REQUIRES_FIXED_ELEMENT_SIZE_RULE.DiagnosticDescriptor);

    var nonDivisibleConstByteLength = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadConstByteLen : IBinaryDeserializable {
          [SequenceByteCount(10)]
          public int[] Items { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonDivisibleConstByteLength.Diagnostics,
        ScalingAndByteLengthValidator.CONST_BYTE_LENGTH_MUST_BE_DIVISIBLE_BY_ELEMENT_SIZE_RULE.DiagnosticDescriptor);

    var varintByteLength = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadVarintByteLen : IBinaryConvertible {
          [WSequenceByteCountOf(nameof(Items))]
          public byte ItemsBytes { get; private set; }

          [NumberFormat(NumberType.ULeb128)]
          [RSequenceByteCount(nameof(ItemsBytes))]
          public ulong[] Items { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        varintByteLength.Diagnostics,
        ScalingAndByteLengthValidator.BYTE_LENGTH_REQUIRES_FIXED_ELEMENT_SIZE_RULE.DiagnosticDescriptor,
        ScalingAndByteLengthValidator.BYTE_LENGTH_REQUIRES_FIXED_ELEMENT_SIZE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestFormatZeroAlignAndReadOnlyListDiagnostics() {
    var badFormatsAndAlign = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [AlignEnd(0)]
        public sealed partial class BadFormatAndAlign : IBinaryConvertible {
          [ElementCount(2)]
          public bool[] FlagsWithoutFmt { get; set; } = [];

          [IntegerFormat(IntegerType.Undefined)]
          public int UndefinedIntFmt { get; set; }

          [NumberFormat(NumberType.Undefined)]
          public float UndefinedNumFmt { get; set; }

          [AlignStart(0)]
          public int BadMemberAlign { get; set; }

          [ElementCount(IntegerType.Undefined)]
          public byte[] UndefinedLenType { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badFormatsAndAlign.Diagnostics,
        ScalingAndByteLengthValidator.ALIGN_MUST_BE_POSITIVE_RULE.DiagnosticDescriptor,
        RequiredIntegerFormatAttributeValidator.BOOLEAN_NEEDS_INTEGER_FORMAT_RULE.DiagnosticDescriptor,
        RequiredIntegerFormatAttributeValidator.INVALID_INTEGER_FORMAT_RULE.DiagnosticDescriptor,
        FloatAttributesCanOnlyBeUsedOnFloatsValidator.INVALID_NUMBER_FORMAT_RULE.DiagnosticDescriptor,
        ScalingAndByteLengthValidator.ALIGN_MUST_BE_POSITIVE_RULE.DiagnosticDescriptor,
        ScalingAndByteLengthValidator.IMMEDIATE_INTEGER_TYPE_UNDEFINED_RULE.DiagnosticDescriptor);

    var badReadOnlyListAndTripleJagged = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadSequences : IBinaryDeserializable {
          [ElementCount(2)]
          public IReadOnlyList<int> ReadOnlyListProp { get; set; } = [];

          public int[][][] TripleJagged { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badReadOnlyListAndTripleJagged.Diagnostics,
        SequenceAttributesCanOnlyBeUsedOnSequencesValidator.UNSUPPORTED_SEQUENCE_TYPE_FOR_LENGTH_RULE.DiagnosticDescriptor,
        Rules.UnsupportedArrayType);

    var constLengthElements = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections;
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;
        using schema.util.sequences;

        namespace foo.bar;

        [BinarySchema]
        public partial class ConstLenHost : IBinaryConvertible {
          public CustomConstList Items { get; } = new();

          [ElementCount(2)]
          public CustomConstList ResizableItems { get; set; } = new();
        }

        public class PlainElem;

        public class CustomConstList : IConstLengthSchemaSequence<CustomConstList, PlainElem> {
          public int Count => 0;
          public PlainElem this[int index] { get => null!; set { } }
          public PlainElem GetDefault() => new();
          public CustomConstList CloneWithNewLength(int newLength) => this;
          public IEnumerator<PlainElem> GetEnumerator() => System.Linq.Enumerable.Empty<PlainElem>();
          IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
        }
        """);
    Assert.IsEmpty(constLengthElements.Diagnostics);
  }
}