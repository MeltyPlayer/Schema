using NUnit.Framework;

namespace schema.binary.attributes;

internal class TerminatedByAttributeTests {
  [Test]
  public void TestTerminatedByDefaultAscii() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class QuotedString : IBinaryConvertible {
          [TerminatedBy('"')]
          public string Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Value (variable, ASCII, terminated &apos;&quot;&apos;)<br/>
        /// </remarks>
        public partial class QuotedString;

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class QuotedString {
          public void Read(IBinaryReader br) {
            this.Value = br.ReadUpTo('"');
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class QuotedString {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Value");
              bw.WriteString(TextEncoding.Ascii, this.Value);
              bw.WriteChar(TextEncoding.Ascii, '"');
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
  public void TestTerminatedByUtf8AndReadOnly() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class DelimitedPacket : IBinaryConvertible {
          [TerminatedBy(':')]
          public readonly string Header = "TAG";

          [TerminatedBy(';')]
          [StringEncoding(TextEncoding.Utf8)]
          public string Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Header (variable, ASCII, terminated &apos;:&apos;)<br/>
        ///     - (indeterminate): Payload (variable, UTF8, terminated &apos;;&apos;)<br/>
        /// </remarks>
        public partial class DelimitedPacket;

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class DelimitedPacket {
          public void Read(IBinaryReader br) {
            br.AssertString(TextEncoding.Ascii, this.Header);
            br.AssertChar(TextEncoding.Ascii, ':');
            this.Payload = br.ReadUpTo(TextEncoding.Utf8, ';');
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class DelimitedPacket {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Header");
              bw.WriteString(TextEncoding.Ascii, this.Header);
              bw.WriteChar(TextEncoding.Ascii, ':');
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Payload");
              bw.WriteString(TextEncoding.Utf8, this.Payload);
              bw.WriteChar(TextEncoding.Utf8, ';');
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}

