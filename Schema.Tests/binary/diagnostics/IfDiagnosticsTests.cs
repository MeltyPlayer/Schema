using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.diagnostics;

internal class IfDiagnosticsTests {
  [Test]
  public void TestIfNonReference() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class BooleanWrapper : IBinaryConvertible {
                                                        [If(IntegerType.Byte)]
                                                        public int field;
                                                      }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        IfNeedsNullableValidator.IF_NEEDS_NULLABLE_TYPE
                                       .DiagnosticDescriptor);
  }

  [Test]
  public void TestIfNonNullable() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class BooleanWrapper : IBinaryConvertible {
                                                        [If(IntegerType.Byte)]
                                                        public A field;
                                                      }

                                                      [BinarySchema]
                                                      public partial class A : IBinaryConvertible {
                                                      }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        IfNeedsNullableValidator.IF_NEEDS_NULLABLE_TYPE
                                       .DiagnosticDescriptor);
  }

  [Test]
  public void TestOutOfOrder() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [RIf(nameof(Field))]
                                                        public int? OtherValue { get; set; }

                                                        [IntegerFormat(IntegerType.Byte)]
                                                        private bool Field { get; set; }
                                                      }

                                                      public class A : IBinaryConvertible { }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics,
                                           Rules
                                               .DependentMustComeAfterSource);
  }

  [Test]
  public void TestPublicPropertySource() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [IntegerFormat(IntegerType.Byte)]
                                                        public bool Field { get; set; }

                                                        [RIf(nameof(Field))]
                                                        public int? OtherValue { get; set; }
                                                      }

                                                      public class A : IBinaryConvertible { }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics,
                                           Rules.SourceMustBePrivate);
  }

  [Test]
  public void TestProtectedPropertySource() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [IntegerFormat(IntegerType.Byte)]
                                                        protected bool Field { get; set; }

                                                        [RIf(nameof(Field))]
                                                        public int? OtherValue { get; set; }
                                                      }

                                                      public class A : IBinaryConvertible { }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics,
                                           Rules.SourceMustBePrivate);
  }

  [Test]
  public void TestInternalPropertySource() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [IntegerFormat(IntegerType.Byte)]
                                                        internal bool Field { get; set; }

                                                        [RIf(nameof(Field))]
                                                        public int? OtherValue { get; set; }
                                                      }

                                                      public class A : IBinaryConvertible { }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics,
                                           Rules.SourceMustBePrivate);
  }

  [Test]
  public void TestPublicFieldSource() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [IntegerFormat(IntegerType.Byte)]
                                                        public bool Field;

                                                        [RIf(nameof(Field))]
                                                        public int? OtherValue { get; set; }
                                                      }

                                                      public class A : IBinaryConvertible { }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics,
                                           Rules.SourceMustBePrivate);
  }

  [Test]
  public void TestProtectedFieldSource() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [IntegerFormat(IntegerType.Byte)]
                                                        protected bool Field;

                                                        [RIf(nameof(Field))]
                                                        public int? OtherValue { get; set; }
                                                      }

                                                      public class A : IBinaryConvertible { }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics,
                                           Rules.SourceMustBePrivate);
  }

  [Test]
  public void TestInternalFieldSource() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryConvertible {
                                                        [IntegerFormat(IntegerType.Byte)]
                                                        internal bool Field;

                                                        [RIf(nameof(Field))]
                                                        public int? OtherValue { get; set; }
                                                      }

                                                      public class A : IBinaryConvertible { }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics,
                                           Rules.SourceMustBePrivate);
  }

  [Test]
  public void TestOutOfOrderReportsDependentMemberName() {
    var structure = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper : IBinaryConvertible {
          [RIf(nameof(SourceFlag))]
          public int? DependentMember { get; set; }

          [IntegerFormat(IntegerType.Byte)]
          private bool SourceFlag { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        Rules.DependentMustComeAfterSource);
    Assert.That(
        structure.Diagnostics[0].GetMessage(),
        Does.Contain("DependentMember"));
  }

  [Test]
  public void TestConditionalShortcutsAndWHasValueDiagnostics() {
    var rIfNotNonBool = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadRIfNot : IBinaryDeserializable {
          public byte Flags { get; private set; }

          [RIfNot(nameof(Flags))]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rIfNotNonBool.Diagnostics,
        ConditionalAttributeValidator.IF_TARGET_NOT_BOOL_RULE.DiagnosticDescriptor);

    var rIfFlagOnFloat = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadRIfFlag : IBinaryDeserializable {
          public float Scale { get; private set; }

          [RIfFlag(nameof(Scale), 1)]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rIfFlagOnFloat.Diagnostics,
        ConditionalAttributeValidator.IF_TARGET_NOT_FLAGGABLE_RULE.DiagnosticDescriptor);

    var orderedBoolCompare = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadBoolCompare : IBinaryDeserializable {
          [IntegerFormat(IntegerType.Byte)]
          public bool Flag { get; private set; }

          [RIf(nameof(Flag), IfCompare.Greater, true)]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        orderedBoolCompare.Diagnostics,
        ConditionalAttributeValidator.IF_ORDERED_COMPARE_ON_BOOL_RULE.DiagnosticDescriptor);

    var badHasValue = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadWHasValue : IBinarySerializable {
          [WHasValue(nameof(NonNull))]
          public byte Flag { get; private set; }

          public int NonNull { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badHasValue.Diagnostics,
        ConditionalAttributeValidator.WHASVALUE_TARGET_NOT_NULLABLE_RULE.DiagnosticDescriptor);

    var rIfNotNonNullable = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NonNullableTarget : IBinaryDeserializable {
          [IntegerFormat(IntegerType.Byte)]
          public bool Skip { get; private set; }

          [RIfNot(nameof(Skip))]
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rIfNotNonNullable.Diagnostics,
        IfNeedsNullableValidator.IF_NEEDS_NULLABLE_TYPE.DiagnosticDescriptor);
  }

  [Test]
  public void TestNullableTargetsUndefinedTypeAndAttributeConflictDiagnostics() {
    var badNullableBoolTarget = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadIfNullableBool : IBinaryDeserializable {
          [If(IntegerType.Byte)]
          [IntegerFormat(IntegerType.Byte)]
          private bool? NullableFlag { get; set; }

          [RIf(nameof(NullableFlag))]
          public int? Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badNullableBoolTarget.Diagnostics,
        ConditionalAttributeValidator.IF_TARGET_NOT_BOOL_RULE.DiagnosticDescriptor);

    var badUndefinedIfAndConflict = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadIfWriteConflict : IBinarySerializable {
          [If(IntegerType.Undefined)]
          [WElementCountOf(nameof(Items))]
          public int? Count { get; private set; }

          [ElementCount(2)]
          public int[] Items { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badUndefinedIfAndConflict.Diagnostics,
        ConditionalAttributeValidator.IF_CONDITION_VALUE_INVALID_RULE.DiagnosticDescriptor,
        ConditionalAttributeValidator.CONDITIONAL_CANNOT_COMBINE_WITH_WRITE_ATTRIBUTE_RULE.DiagnosticDescriptor,
        WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator.WLENGTH_OF_SEQUENCE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE.DiagnosticDescriptor);

    var badInjectConflict = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InjectProvider : IBinaryDeserializable {
          [ProvideToContext]
          public int Value { get; set; }

          public BadInjectWithBinaryAttr Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class BadInjectWithBinaryAttr : IBinaryDeserializable {
          [InjectFromContext]
          [IntegerFormat(IntegerType.Byte)]
          public int HeaderVal { get; set; }
        }
        """)[1];
    BinarySchemaTestUtil.AssertDiagnostics(
        badInjectConflict.Diagnostics,
        InjectValidator.INJECT_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestRIfNotFlagAndRemainingBytesDiagnostics() {
    var nonNullableRem = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NonNullableRemBytes : IBinaryDeserializable {
          [RIfRemainingBytesAtLeast(4)]
          public uint Tail { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonNullableRem.Diagnostics,
        IfNeedsNullableValidator.IF_NEEDS_NULLABLE_TYPE.DiagnosticDescriptor);

    var zeroRemBytes = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ZeroRemBytes : IBinaryDeserializable {
          [RIfRemainingBytesAtLeast(0)]
          public uint? Tail { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        zeroRemBytes.Diagnostics,
        ConditionalAttributeValidator.IF_REMAINING_BYTES_MUST_BE_POSITIVE_RULE.DiagnosticDescriptor);

    var badCombinedGuard = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class CombinedIfGuards : IBinaryDeserializable {
          public byte Flags { get; private set; }

          [RIfNotFlag(nameof(Flags), (byte) 1)]
          [RIfRemainingBytesAtLeast(4)]
          public uint? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badCombinedGuard.Diagnostics,
        ConditionalAttributeValidator.MULTIPLE_IF_ATTRIBUTES_RULE.DiagnosticDescriptor);

    var badNotFlagTarget = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadNotFlagTarget : IBinaryDeserializable {
          public float NotFlags { get; private set; }

          [RIfNotFlag(nameof(NotFlags), 1)]
          public uint? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badNotFlagTarget.Diagnostics,
        ConditionalAttributeValidator.IF_TARGET_NOT_FLAGGABLE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestWIsNullAndFlagPropagationDiagnostics() {
    var readOnlyFlags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ReadOnlyFlagsPacket : IBinaryConvertible {
          [WHasValueFlag((byte) 1, nameof(Extra))]
          public byte Flags { get; }

          [RIfFlag(nameof(Flags), (byte) 1)]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readOnlyFlags.Diagnostics,
        ConditionalAttributeValidator.WHASVALUE_FLAG_REQUIRES_WRITABLE_INTEGER_OR_ENUM_RULE.DiagnosticDescriptor);

    var boolFlags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BoolFlagsPacket : IBinaryConvertible {
          [IntegerFormat(IntegerType.Byte)]
          [WIsNullFlag((byte) 1, nameof(Extra))]
          public bool Flags { get; private set; }

          [RIfNotFlag(nameof(Flags), (byte) 1)]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        boolFlags.Diagnostics,
        ConditionalAttributeValidator.WHASVALUE_FLAG_REQUIRES_WRITABLE_INTEGER_OR_ENUM_RULE.DiagnosticDescriptor,
        ConditionalAttributeValidator.IF_TARGET_NOT_FLAGGABLE_RULE.DiagnosticDescriptor);

    var overlappingAndZeroFlags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class OverlappingFlagsPacket : IBinaryConvertible {
          [WHasValueFlag((byte) 0x03, nameof(A))]
          [WIsNullFlag((byte) 0x02, nameof(B))]
          public byte Flags { get; private set; }

          [RIfFlag(nameof(Flags), (byte) 0x01)]
          public int? A { get; set; }

          [RIfNotFlag(nameof(Flags), (byte) 0x02)]
          public int? B { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        overlappingAndZeroFlags.Diagnostics,
        ConditionalAttributeValidator.WHASVALUE_FLAG_INVALID_BITMASK_RULE.DiagnosticDescriptor);

    var zeroFlag = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ZeroFlagPacket : IBinaryConvertible {
          [WIsNullFlag((byte) 0, nameof(Extra))]
          public byte Flags { get; private set; }

          [RIfNotFlag(nameof(Flags), (byte) 1)]
          public int? Extra { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        zeroFlag.Diagnostics,
        ConditionalAttributeValidator.WHASVALUE_FLAG_INVALID_BITMASK_RULE.DiagnosticDescriptor);

    var badIsNullNonNullableTarget = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadIsNullTarget : IBinarySerializable {
          [WIsNull(nameof(Val))]
          [IntegerFormat(IntegerType.Byte)]
          public bool OmitVal { get; private set; }

          public int Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badIsNullNonNullableTarget.Diagnostics,
        ConditionalAttributeValidator.WHASVALUE_TARGET_NOT_NULLABLE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestNullIfDiagnostics() {
    var nonNullable = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NonNullableNullIf : IBinaryConvertible {
          [NullIf(-1f)]
          public float Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonNullable.Diagnostics,
        ConditionalAttributeValidator.NULLIF_REQUIRES_NULLABLE_RULE.DiagnosticDescriptor);

    var unsupportedString = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnsupportedNullIf : IBinaryConvertible {
          [NullIf("")]
          [NullTerminated]
          public string? Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unsupportedString.Diagnostics,
        ConditionalAttributeValidator.NULLIF_UNSUPPORTED_TARGET_RULE.DiagnosticDescriptor);

    var missingSentinelForOrdered = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MissingSentinelNullIf : IBinaryConvertible {
          [NullIf(IfCompare.Less, 0f)]
          public float? Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingSentinelForOrdered.Diagnostics,
        ConditionalAttributeValidator.NULLIF_INVALID_SENTINEL_RULE.DiagnosticDescriptor);

    var orderedBool = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class OrderedBoolNullIf : IBinaryConvertible {
          [IntegerFormat(IntegerType.Byte)]
          [NullIf(IfCompare.Greater, false, Sentinel = false)]
          public bool? Flag { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        orderedBool.Diagnostics,
        ConditionalAttributeValidator.NULLIF_INVALID_SENTINEL_RULE.DiagnosticDescriptor);

    var wrongEnumSentinel = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum EnumA : byte { Zero = 0 }
        public enum EnumB : byte { Zero = 0 }

        [BinarySchema]
        public sealed partial class WrongEnumNullIf : IBinaryConvertible {
          [NullIf(EnumB.Zero)]
          public EnumA? Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        wrongEnumSentinel.Diagnostics,
        ConditionalAttributeValidator.NULLIF_INVALID_SENTINEL_RULE.DiagnosticDescriptor);

    var conflictWithRIf = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NullIfAndRIfConflict : IBinaryConvertible {
          [RIfRemainingBytesAtLeast(4)]
          [NullIf(-1f)]
          public float? Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        conflictWithRIf.Diagnostics,
        ConditionalAttributeValidator.NULLIF_UNSUPPORTED_TARGET_RULE.DiagnosticDescriptor);
  }
}