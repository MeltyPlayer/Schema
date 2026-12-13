using NUnit.Framework;


namespace schema.binary.attributes;

internal partial class StringLengthAttributeTests {
  [Test]
  public void TestConstString() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class StringWrapper {
          public readonly string Field = "foo";
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class StringWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class StringWrapper {
          public void Read(IBinaryReader br) {
            br.AssertString(this.Field);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class StringWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteString(this.Field);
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
  public void TestConstLengthString() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class StringWrapper {
          [CharCount(3)]
          public string Field;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x3 (3 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (3 B, ASCII, 3 chars)<br/>
        /// </remarks>
        public partial class StringWrapper {
          public const int SCHEMA_SIZE = 0x3;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class StringWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadString(3);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class StringWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteStringWithExactCharCount(this.Field, 3);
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
  public void TestConstLengthString0() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class StringWrapper {
          [CharCount((uint) 0)]
          public string Field;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (0 B, ASCII, 0 chars)<br/>
        /// </remarks>
        public partial class StringWrapper {
          public const int SCHEMA_SIZE = 0x0;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class StringWrapper {
          public void Read(IBinaryReader br) {
            this.Field = "";
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class StringWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteStringWithExactCharCount(this.Field, 0);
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