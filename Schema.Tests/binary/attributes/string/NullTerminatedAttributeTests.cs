using NUnit.Framework;


namespace schema.binary.attributes;

internal class NullTerminatedAttributeTests {
  [Test]
  public void TestNullTerminated() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class intsWrapper : IBinaryConvertible {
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
        ///     - 0x00: Field (variable, ASCII, null-terminated)<br/>
        /// </remarks>
        public partial class intsWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class intsWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadNullTerminatedString();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class intsWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteNullTerminatedString(this.Field);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  /// <summary>
  ///   Regression test: non-schema attributes that come *after* a schema
  ///   attribute used to be passed into the schema attribute lookup, which
  ///   threw because the type could not be found.
  /// </summary>
  [Test]
  public void TestNullTerminatedFollowedByNonSchemaAttribute() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public class CustomAttribute : System.Attribute { }

        [BinarySchema]
        public partial class intsWrapper : IBinaryConvertible {
          [NullTerminated]
          [Custom]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, ASCII, null-terminated)<br/>
        /// </remarks>
        public partial class intsWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class intsWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadNullTerminatedString();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class intsWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteNullTerminatedString(this.Field);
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