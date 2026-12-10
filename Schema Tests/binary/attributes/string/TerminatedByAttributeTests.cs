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
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Value: 0x0<br/>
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
              bw.WriteString(StringEncodingType.ASCII, this.Value);
              bw.WriteChar(StringEncodingType.ASCII, '"');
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
          [StringEncoding(StringEncodingType.UTF8)]
          public string Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Header: 0x0<br/>
        ///     - Payload: (indeterminate)<br/>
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
            br.AssertString(StringEncodingType.ASCII, this.Header);
            br.AssertChar(StringEncodingType.ASCII, ':');
            this.Payload = br.ReadUpTo(StringEncodingType.UTF8, ';');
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
              bw.WriteString(StringEncodingType.ASCII, this.Header);
              bw.WriteChar(StringEncodingType.ASCII, ':');
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Payload");
              bw.WriteString(StringEncodingType.UTF8, this.Payload);
              bw.WriteChar(StringEncodingType.UTF8, ';');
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

