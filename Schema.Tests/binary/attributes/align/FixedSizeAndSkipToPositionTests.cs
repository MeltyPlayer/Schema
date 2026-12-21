using NUnit.Framework;

using schema.binary.codegen;
using schema.binary.validators;


namespace schema.binary.attributes;

internal class FixedSizeAndSkipToPositionTests {
  [Test]
  public void TestFixedSizeAndSkipToPosition() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [FixedSize(16, FillByte = 0xAA)]
        public partial class Wrapper : IBinaryConvertible {
          public byte Header { get; set; }

          [SkipToPosition(8, FillByte = 0xFF)]
          public uint Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x10 (16 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Header (1 B, U8)<br/>
        ///     - 0x01: [SkipToPosition(8)] (7 B, fill 0xFF)<br/>
        ///     - 0x08: Value (4 B, U32)<br/>
        ///     - 0x0C: [FixedSize(16)] (4 B, fill 0xAA)<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x10;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            var _containerStartPos = br.Position;
            this.Header = br.ReadByte();
            br.SkipToContainerOffset(_containerStartPos, 8L, 0xFF);
            this.Value = br.ReadUInt32();
            br.SkipToContainerOffset(_containerStartPos, 16L, 0xAA);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            var _containerStartPos = bw.GetLocalPosition();
            bw.WriteByte(this.Header);
            bw.WritePaddingToContainerOffset(_containerStartPos, 8L, 0xFF);
            bw.WriteUInt32(this.Value);
            bw.WritePaddingToContainerOffset(_containerStartPos, 16L, 0xAA);
          }
        }

        """);
  }

  [Test]
  public void TestDynamicPrecedingMemberFallsBackFromSpanFastPath() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [FixedSize(32)]
        public partial class Wrapper : IBinaryConvertible {
          [NullTerminated]
          public string Name { get; set; } = "";

          [SkipToPosition(16)]
          public uint Flags { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x20 (32 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Name (variable, ASCII, null-terminated)<br/>
        ///     - (indeterminate): [SkipToPosition(16)] (dynamic)<br/>
        ///     - 0x10: Flags (4 B, U32)<br/>
        ///     - 0x14: [FixedSize(32)] (12 B)<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x20;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            var _containerStartPos = br.Position;
            this.Name = br.ReadNullTerminatedString();
            br.SkipToContainerOffset(_containerStartPos, 16L);
            this.Flags = br.ReadUInt32();
            br.SkipToContainerOffset(_containerStartPos, 32L);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            var _containerStartPos = bw.GetLocalPosition();
            bw.WriteNullTerminatedString(this.Name);
            bw.WritePaddingToContainerOffset(_containerStartPos, 16L);
            bw.WriteUInt32(this.Flags);
            bw.WritePaddingToContainerOffset(_containerStartPos, 32L);
          }
        }

        """);
  }

  [Test]
  public void TestFixedSizeAbstractAndDerivedDiagnostics() {
    var absDiags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [FixedSize(16)]
        public abstract partial class BaseFixed : IBinaryConvertible {
          public int A { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        absDiags,
        FixedSizeAndSkipToPositionValidator
            .FIXED_SIZE_CANNOT_BE_ON_ABSTRACT_TYPE_RULE
            .DiagnosticDescriptor);

    var inherited = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [FixedSize(16)]
        public partial class BaseLeaf : IBinaryConvertible {
          public int A { get; set; }
        }

        [BinarySchema]
        public partial class DerivedBad : BaseLeaf {
          public int B { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        inherited[1].Diagnostics,
        FixedSizeAndSkipToPositionValidator
            .CANNOT_INHERIT_FROM_FIXED_SIZE_TYPE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestFixedSizeEndModifierAndOverflowDiagnostics() {
    var endConflict = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [FixedSize(16)]
        [PadEnd(4)]
        public partial class BadContainer : IBinaryConvertible {
          public int A { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        endConflict,
        FixedSizeAndSkipToPositionValidator
            .FIXED_SIZE_CANNOT_COMBINE_WITH_END_MODIFIERS_RULE
            .DiagnosticDescriptor);

    var overflow = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [FixedSize(8)]
        public partial class TooSmall : IBinaryConvertible {
          public int A { get; set; }
          [SkipToPosition(6)]
          public int B { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        overflow,
        FixedSizeAndSkipToPositionValidator
            .FIXED_SIZE_SMALLER_THAN_MEMBERS_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestSkipToPositionConflictsAndOverlapDiagnostics() {
    var overlap = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadSkip : IBinaryConvertible {
          public ulong Header { get; set; }

          [SkipToPosition(4)]
          public uint Overlap { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        overlap,
        FixedSizeAndSkipToPositionValidator
            .SKIP_TO_POSITION_OVERLAPS_PRECEDING_MEMBERS_RULE
            .DiagnosticDescriptor);

    var padConflict = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadPad : IBinaryConvertible {
          [SkipToPosition(8)]
          [PadStart(2)]
          public uint Value { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        padConflict,
        FixedSizeAndSkipToPositionValidator
            .SKIP_TO_POSITION_CANNOT_COMBINE_WITH_PAD_START_RULE
            .DiagnosticDescriptor);

    var negative = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadNeg : IBinaryConvertible {
          [SkipToPosition(-1)]
          public uint Value { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        negative,
        FixedSizeAndSkipToPositionValidator
            .SKIP_TO_POSITION_MUST_BE_NON_NEGATIVE_RULE
            .DiagnosticDescriptor);

    var ptrConflict = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadPtr : IBinaryDeserializable {
          public uint Ptr { get; set; }

          [SkipToPosition(8)]
          [RAtPointer(nameof(Ptr))]
          public uint Value { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        ptrConflict,
        FixedSizeAndSkipToPositionValidator
            .SKIP_TO_POSITION_CANNOT_COMBINE_WITH_OFFSET_OR_QUEUE_RULE
            .DiagnosticDescriptor);
  }
}

