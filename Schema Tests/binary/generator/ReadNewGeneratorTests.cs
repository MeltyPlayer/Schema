using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.text;

internal class ReadNewGeneratorTests {
  [Test]
  public void TestPositionalRecordReadNewGeneration() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial record Packet(
            [property: WElementCountOf(nameof(Values))] int Count,
            [property: RElementCount(nameof(Count))] int[] Values,
            [property: CharCount(4)] string Tag) : IBinaryConvertible<Packet>;
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x8 / 8 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Count (4 B, I32, count -&gt; Values)<br/>
        ///     - 0x04: Values (variable, I32[])<br/>
        ///     - (indeterminate): Tag (4 B, ASCII, 4 chars)<br/>
        /// </remarks>
        public partial record Packet;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial record Packet {
          public static global::foo.bar.Packet ReadNew(IBinaryReader br) {
            int _m_Count = default!;
            int[] _m_Values = default!;
            string _m_Tag = default!;
            _m_Count = br.ReadInt32();
            _m_Values = SequencesUtil.AllocateOrReuseUnmanagedArray(_m_Values, _m_Count);
            br.ReadInt32s(_m_Values);
            _m_Tag = br.ReadString(4);
            return new global::foo.bar.Packet(_m_Count, _m_Values, _m_Tag);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial record Packet {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Count");
              bw.WriteInt32(Values.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Values");
              bw.WriteInt32s(this.Values);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Tag");
              bw.WriteStringWithExactCharCount(this.Tag, 4);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestImmutableRecordDiagnostics() {
    var selfProvideDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ProvideToContext]
        public partial record SelfProviding(int A) : IBinaryConvertible<SelfProviding>;
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        selfProvideDiags,
        ExtensionFeatureValidators.READ_NEW_CANNOT_SELF_PROVIDE_RULE.DiagnosticDescriptor);

    var childCycleDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ChildNode : IBinaryConvertible, IChildOf<ImmutableParent> {
          public ImmutableParent Parent { get; set; } = null!;
          public int X { get; set; }
        }

        [BinarySchema]
        public partial record ImmutableParent(ChildNode Child) : IBinaryConvertible<ImmutableParent>;
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        childCycleDiags,
        ExtensionFeatureValidators.READ_NEW_CANNOT_ASSIGN_CHILD_PARENT_RULE.DiagnosticDescriptor);

    var instanceMethodDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial record BadAssertRecord(
            [property: Assert(nameof(IsPositive))] int Value) : IBinaryConvertible<BadAssertRecord> {
          private bool IsPositive(int v) => v > 0;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        instanceMethodDiags,
        ExtensionFeatureValidators.READ_NEW_REQUIRES_STATIC_METHOD_RULE.DiagnosticDescriptor);

    var rLogicDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial record BadLogicRecord(int Value) : IBinaryConvertible<BadLogicRecord> {
          [RLogic]
          private void CustomRead(IBinaryReader br) {}
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rLogicDiags,
        ExtensionFeatureValidators.READ_NEW_CANNOT_RUN_INSTANCE_RLOGIC_RULE.DiagnosticDescriptor);

    var ignoredRequired = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class CtxContainer : IBinaryConvertible {
          [ProvideToContext]
          [Ignore]
          public required uint Version { get; init; }

          public uint Value { get; set; }
        }
        """);
    Assert.That(ignoredRequired.Reader, Does.Not.Contain("static CtxContainer ReadNew("));
    Assert.That(ignoredRequired.Reader, Does.Contain("void Read(IBinaryReader br)"));
  }
}

