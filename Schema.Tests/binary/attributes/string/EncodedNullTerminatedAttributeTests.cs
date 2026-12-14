using NUnit.Framework;


namespace schema.binary.attributes;

internal class EncodedNullTerminatedAttributeTests {
  [Test]
  public void TestNullTerminated() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class intsWrapper : IBinaryConvertible {
          [StringEncoding(TextEncoding.Utf8)]
          [NullTerminated]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, UTF8, null-terminated)<br/>
        /// </remarks>
        public partial class intsWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        public partial class intsWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadNullTerminatedString(TextEncoding.Utf8);
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class intsWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteNullTerminatedString(TextEncoding.Utf8, this.Field);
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