using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.text;

internal class IfDiagnosticsTests {
  [Test]
  public void TestIfNonReference() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class BooleanWrapper : IBinaryConvertible {
                                                        [If(SchemaIntegerType.Byte)]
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
                                                        [If(SchemaIntegerType.Byte)]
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

                                                        [IntegerFormat(SchemaIntegerType.Byte)]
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
                                                        [IntegerFormat(SchemaIntegerType.Byte)]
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
                                                        [IntegerFormat(SchemaIntegerType.Byte)]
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
                                                        [IntegerFormat(SchemaIntegerType.Byte)]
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
                                                        [IntegerFormat(SchemaIntegerType.Byte)]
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
                                                        [IntegerFormat(SchemaIntegerType.Byte)]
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
                                                        [IntegerFormat(SchemaIntegerType.Byte)]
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

          [IntegerFormat(SchemaIntegerType.Byte)]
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
          [IntegerFormat(SchemaIntegerType.Byte)]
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
          [IntegerFormat(SchemaIntegerType.Byte)]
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
          [If(SchemaIntegerType.Byte)]
          [IntegerFormat(SchemaIntegerType.Byte)]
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
          [If(SchemaIntegerType.Undefined)]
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
          [ProvideFromContext]
          public int Value { get; set; }

          public BadInjectWithBinaryAttr Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class BadInjectWithBinaryAttr : IBinaryDeserializable {
          [InjectIntoContext]
          [IntegerFormat(SchemaIntegerType.Byte)]
          public int HeaderVal { get; set; }
        }
        """)[1];
    BinarySchemaTestUtil.AssertDiagnostics(
        badInjectConflict.Diagnostics,
        InjectValidator.INJECT_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE.DiagnosticDescriptor);
  }
}