using NUnit.Framework;


namespace schema.binary.text;

internal class SequenceDiagnosticsTests {
  [Test]
  public void TestFailsIfOutOfOrder() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper : IBinaryDeserializable {
                                                        [RSequenceLength("Count")]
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
                                                        [RSequenceLength("Count")]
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
                                                        [SequenceLength(SchemaIntegerType.UINT32)]
                                                        public SequenceImpl<int> Field1 { get; set; }
                                                    
                                                        [RSequenceLength("Count")]
                                                        public SequenceImpl<int> Field2 { get; set; }
                                                    
                                                        [Ignore]
                                                        public int Count { get; set; }
                                                      }
                                                    
                                                      public class SequenceImpl<T> : ISequence<SequenceImpl<T>, T> { 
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
                                                        [SequenceLength(SchemaIntegerType.UINT32)]
                                                        public SequenceImpl<int, int> Field1 { get; set; }
                                                    
                                                        [RSequenceLength("Count")]
                                                        public SequenceImpl<int, int> Field2 { get; set; }
                                                    
                                                        [Ignore]
                                                        public int Count { get; set; }
                                                      }
                                                    
                                                      public class SequenceImpl<T1, T2> : ISequence<SequenceImpl<(T1 First, T2 Second)>, (T1 First, T2 Second)> { 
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
          [RSequenceLength("Parent.ExpectedLen")]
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
          [RSequenceLength("Parent.ExpectedLen")]
          public byte[] Data { get; set; } = [];

          public Root Parent { get; set; } = null!;
          public int Index { get; set; }
        }
        """);
    Assert.IsEmpty(all[1].Diagnostics);
  }
}