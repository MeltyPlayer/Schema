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
                                                        [If(SchemaIntegerType.BYTE)]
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
                                                        [If(SchemaIntegerType.BYTE)]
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

                                                        [IntegerFormat(SchemaIntegerType.BYTE)]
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
                                                        [IntegerFormat(SchemaIntegerType.BYTE)]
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
                                                        [IntegerFormat(SchemaIntegerType.BYTE)]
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
                                                        [IntegerFormat(SchemaIntegerType.BYTE)]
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
                                                        [IntegerFormat(SchemaIntegerType.BYTE)]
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
                                                        [IntegerFormat(SchemaIntegerType.BYTE)]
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
                                                        [IntegerFormat(SchemaIntegerType.BYTE)]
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

          [IntegerFormat(SchemaIntegerType.BYTE)]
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
}