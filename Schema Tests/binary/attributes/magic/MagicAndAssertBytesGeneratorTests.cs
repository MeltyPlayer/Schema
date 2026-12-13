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
            br.AssertString("RIFF");
            br.AssertByte(0x01);
            br.AssertByte(0xFE);
            br.AssertNullTerminatedString("END!");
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
            bw.PushContainerScope();
            try {
              bw.WriteString("RIFF");
              bw.MarkStartOfMember("Size");
              bw.WriteByte(0x01);
              bw.WriteByte(0xFE);
              bw.WriteNullTerminatedString("END!");
              bw.WriteUInt32(this.Size);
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
  public void TestMagicNonAsciiEncodingIncludesAttributesImport() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Endianness(Endianness.BigEndian)]
        [Magic("AB", Encoding = TextEncoding.Utf16)]
        public partial class Utf16Magic : IBinaryConvertible {
          public ushort Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x6 (6 bytes)<br/>
        ///   Endianness: BigEndian<br/>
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
            br.PushContainerEndianness(Endianness.BigEndian);
            br.AssertString(TextEncoding.Utf16, "AB");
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

        public partial class Utf16Magic {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.PushContainerEndianness(Endianness.BigEndian);
              bw.WriteString(TextEncoding.Utf16, "AB");
              bw.MarkStartOfMember("Value");
              bw.WriteUInt16(this.Value);
              bw.MarkEndOfMember();
              bw.PopEndianness();
            }
            finally {
              bw.PopContainerScope();
            }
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
}

