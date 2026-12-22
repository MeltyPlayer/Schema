using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class MagicAndAssertBytesGeneratorTests {
  [Test]
  public void TestContainerMagicAndMemberAssertBytesWithConst() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Magic("RIFF")]
        public partial class ChunkHeader : IBinaryConvertible {
          public const uint UNTOUCHED_CONST = 123;

          [AssertBytes(0x01, 0xFE)]
          [Magic("END!", NullTerminated = true)]
          public uint Size { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xF (15 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic(&quot;RIFF&quot;) (4 B, ASCII)<br/>
        ///     - 0x04: AssertBytes (2 B)<br/>
        ///     - 0x06: Magic(&quot;END!&quot;) (5 B, ASCII, null-terminated)<br/>
        ///     - 0x0B: Size (4 B, U32)<br/>
        /// </remarks>
        public partial class ChunkHeader {
          public const int SCHEMA_SIZE = 0xF;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ChunkHeader {
          public void Read(IBinaryReader br) {
            br.AssertBytes("RIFF"u8);
            br.AssertBytes([0x01, 0xFE]);
            br.AssertBytes("END!\0"u8);
            this.Size = br.ReadUInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ChunkHeader {
          public void Write(IBinaryWriter bw) {
            bw.WriteBytes("RIFF"u8);
            bw.WriteBytes([0x01, 0xFE]);
            bw.WriteBytes("END!\0"u8);
            bw.WriteUInt32(this.Size);
          }
        }

        """);
  }

  [Test]
  public void TestMagicNonAsciiEncodingIncludesAttributesImport() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Magic("AB", Encoding = TextEncoding.Utf16)]
        public partial class Utf16Magic : IBinaryConvertible {
          public ushort Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x6 (6 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic(&quot;AB&quot;) (4 B, UTF16)<br/>
        ///     - 0x04: Value (2 B, U16)<br/>
        /// </remarks>
        public partial class Utf16Magic {
          public const int SCHEMA_SIZE = 0x6;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class Utf16Magic {
          public void Read(IBinaryReader br) {
            br.AssertString(TextEncoding.Utf16, "AB");
            this.Value = br.ReadUInt16();
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class Utf16Magic {
          public void Write(IBinaryWriter bw) {
            bw.WriteString(TextEncoding.Utf16, "AB");
            bw.WriteUInt16(this.Value);
          }
        }

        """);
  }

  [Test]
  public void TestMagicStaticUtf16AndWindows1252EmitsRawBytes() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Endianness(Endianness.BigEndian)]
        [Magic("AB", Encoding = TextEncoding.Utf16)]
        public partial class StaticUtf16Magic : IBinaryConvertible {
          [Magic("\u20AC\u00E9", Encoding = TextEncoding.Windows1252)]
          public ushort Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x8 (8 bytes)<br/>
        ///   Endianness: BigEndian<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic(&quot;AB&quot;) (4 B, UTF16)<br/>
        ///     - 0x04: Magic(&quot;€é&quot;) (2 B, Windows1252)<br/>
        ///     - 0x06: Value (2 B, U16)<br/>
        /// </remarks>
        public partial class StaticUtf16Magic {
          public const int SCHEMA_SIZE = 0x8;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class StaticUtf16Magic {
          public void Read(IBinaryReader br) {
            br.PushContainerEndianness(Endianness.BigEndian);
            br.AssertBytes([0x00, 0x41, 0x00, 0x42]);
            br.AssertBytes([0x80, 0xE9]);
            this.Value = br.ReadUInt16();
            br.PopEndianness();
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class StaticUtf16Magic {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerEndianness(Endianness.BigEndian);
            bw.WriteBytes([0x00, 0x41, 0x00, 0x42]);
            bw.WriteBytes([0x80, 0xE9]);
            bw.WriteUInt16(this.Value);
            bw.PopEndianness();
          }
        }

        """);
  }

  [Test]
  public void TestOrphanMagicAndAssertBytesWithoutBinarySchemaProducesDiagnostic() {
    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary.attributes;

        namespace foo.bar;

        [Magic("BAD")]
        public sealed class NotASchema {
          [AssertBytes(1, 2)]
          public int Value { get; set; }
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        diagnostics,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
            .DiagnosticDescriptor,
        OrphanBinaryAttributeValidator
            .BINARY_SCHEMA_ATTRIBUTE_WITHOUT_BINARY_SCHEMA_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestReverseBytesMagicCodegenAndDiagnostics() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Magic("NODE", ReverseBytes = true)]
        public sealed partial class ReversedNodeHeader : IBinaryConvertible {
          public uint Size { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x8 (8 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic(&quot;NODE&quot;) (4 B, ASCII, reversed)<br/>
        ///     - 0x04: Size (4 B, U32)<br/>
        /// </remarks>
        public partial class ReversedNodeHeader {
          public const int SCHEMA_SIZE = 0x8;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ReversedNodeHeader {
          public void Read(IBinaryReader br) {
            br.AssertBytes("EDON"u8);
            this.Size = br.ReadUInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ReversedNodeHeader {
          public void Write(IBinaryWriter bw) {
            bw.WriteBytes("EDON"u8);
            bw.WriteUInt32(this.Size);
          }
        }

        """);

    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Magic("BAD", NullTerminated = true, ReverseBytes = true)]
        public sealed partial class BadReversedMagic : IBinaryConvertible {
          [Magic("U16", Encoding = TextEncoding.Utf16, ReverseBytes = true)]
          public uint Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        MagicValidator.MAGIC_REVERSE_BYTES_INVALID_RULE.DiagnosticDescriptor,
        MagicValidator.MAGIC_REVERSE_BYTES_INVALID_RULE.DiagnosticDescriptor);
  }
}

