using System.Linq;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal sealed class ParallelSequenceAndSparseSliceTests {
  [Test]
  public void TestParallelStringCharCountsCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class StrgPacket : IBinaryConvertible {
          [WElementCountOf(nameof(Strings))]
          private ushort count_;

          [RElementCount(nameof(count_))]
          [WCharCountOf(nameof(Strings))]
          private byte[] lengths_ = [];

          [RCharCount(nameof(lengths_))]
          public string[] Strings { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: count_ (2 B, U16, count -&gt; Strings)<br/>
        ///     - 0x02: lengths_ (variable, U8[])<br/>
        ///     - (indeterminate): Strings (variable, ASCII[])<br/>
        /// </remarks>
        public partial class StrgPacket;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class StrgPacket {
          public void Read(IBinaryReader br) {
            this.count_ = br.ReadUInt16();
            this.lengths_ = SequencesUtil.AllocateOrReuseUnmanagedArray(this.lengths_, this.count_);
            br.ReadBytes(this.lengths_);
            this.Strings = SequencesUtil.AllocateOrReuseArray(this.Strings, this.lengths_.Length);
            for (var i = 0; i < this.Strings.Length; ++i) {
              this.Strings[i] = br.ReadString(this.lengths_[i]);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class StrgPacket {
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt16((ushort) Strings.Length);
            for (var i = 0; i < this.Strings.Length; ++i) {
              bw.WriteByte((byte) this.Strings[i].Length);
            }
            foreach (var e in this.Strings) {
              bw.WriteString(e);
            }
          }
        }

        """);
  }

  [Test]
  public void TestSlice2DiagnosticRules() {
    var outerCountPassedSeq = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OuterSeqCountHost : IBinaryDeserializable {
          public byte N { get; set; }

          [RElementCount(nameof(N))]
          public byte[] Counts { get; set; } = [];

          [RElementCount(nameof(Counts))]
          public byte[][] Rows { get; set; } = [];
        }
        """);
    Assert.That(
        outerCountPassedSeq.Select(d => d.Id),
        Does.Contain(RLengthMustPointToAnIntegerValidator
            .RSEQUENCE_LENGTH_PASSED_INTEGER_SEQUENCE_RULE
            .DiagnosticDescriptor.Id));

    var innerOnFlatSeq = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class InnerOnFlatHost : IBinaryDeserializable {
          public byte N { get; set; }

          [RElementCount(nameof(N))]
          public byte[] Counts { get; set; } = [];

          [RElementCount(nameof(N))]
          [InnerRElementCount(nameof(Counts))]
          public byte[] Flat { get; set; } = [];
        }
        """);
    Assert.That(
        innerOnFlatSeq.Select(d => d.Id),
        Does.Contain(SequenceAttributesCanOnlyBeUsedOnSequencesValidator
            .INNER_SEQUENCE_ATTRIBUTE_REQUIRES_JAGGED_SEQUENCE_RULE
            .DiagnosticDescriptor.Id));

    var wCharScalarToArray = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadScalarWChar : IBinaryConvertible {
          [WCharCountOf(nameof(Strings))]
          public byte Len { get; private set; }

          [ElementCount(1)]
          [RCharCount(nameof(Len))]
          public string[] Strings { get; set; } = [];
        }
        """);
    Assert.That(
        wCharScalarToArray.Select(d => d.Id),
        Does.Contain(WLengthOfMustPointToTheCorrectTypeValidator
            .WLENGTH_OF_STRING_MUST_POINT_TO_A_STRING_RULE
            .DiagnosticDescriptor.Id));

    var wCharSeqToScalar = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadSeqWChar : IBinaryConvertible {
          [ElementCount(1)]
          [WCharCountOf(nameof(Name))]
          public byte[] Lens { get; set; } = [];

          [NullTerminated]
          public string Name { get; set; } = "";
        }
        """);
    Assert.That(
        wCharSeqToScalar.Select(d => d.Id),
        Does.Contain(WLengthOfMustPointToTheCorrectTypeValidator
            .WLENGTH_OF_STRING_MUST_POINT_TO_A_STRING_RULE
            .DiagnosticDescriptor.Id));

    var wElemSeqToFlat = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadSeqWElement : IBinaryConvertible {
          [ElementCount(1)]
          [WElementCountOf(nameof(Flat))]
          public byte[] Counts { get; set; } = [];

          [ElementCount(1)]
          public int[] Flat { get; set; } = [];
        }
        """);
    Assert.That(
        wElemSeqToFlat.Select(d => d.Id),
        Does.Contain(WLengthOfMustPointToTheCorrectTypeValidator
            .WLENGTH_OF_SEQUENCE_MUST_POINT_TO_A_SEQUENCE_RULE
            .DiagnosticDescriptor.Id));

    var wPtrNullabilityMismatch = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadParallelNullability : IBinaryConvertible {
          [ElementCount(2)]
          [WPointerTo(nameof(Strings))]
          public uint[] Offsets { get; set; } = [];

          [RAtPointerOrNull(nameof(Offsets))]
          [NullTerminated]
          public string?[] Strings { get; set; } = [];
        }
        """);
    Assert.That(
        wPtrNullabilityMismatch.Select(d => d.Id),
        Does.Contain(WPointerToNeedsToBeUsedOnRightNullabilityValidator
            .WPOINTER_TO_CAN_ONLY_BE_USED_ON_NON_NULLABLE_RULE
            .DiagnosticDescriptor.Id));

    var wPtrSeqToScalar = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadParallelPtrToScalar : IBinaryConvertible {
          [ElementCount(1)]
          [WPointerTo(nameof(Target))]
          public uint[] Offsets { get; set; } = [];

          public int Target { get; set; }
        }
        """);
    Assert.That(
        wPtrSeqToScalar.Select(d => d.Id),
        Does.Contain(WPointerToCanOnlyBeUsedOnIntegersValidator
            .WPOINTER_TO_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
            .DiagnosticDescriptor.Id));

    var badSiblingOffset = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadSiblingHost : IBinaryDeserializable {
          public float NotAnOffset { get; set; }

          [ElementCount(1)]
          public uint[] Offsets { get; set; } = [];

          [ElementCount(1)]
          [RScopedToNextOffset(nameof(Offsets), SiblingOffsets = [nameof(NotAnOffset)])]
          public byte[][] Chunks { get; set; } = [];
        }
        """);
    Assert.That(
        badSiblingOffset.Select(d => d.Id),
        Does.Contain(ScopedToNextOffsetValidator
            .SCOPED_TO_NEXT_OFFSET_INVALID_SIBLING_OFFSET_RULE
            .DiagnosticDescriptor.Id));
  }
}
