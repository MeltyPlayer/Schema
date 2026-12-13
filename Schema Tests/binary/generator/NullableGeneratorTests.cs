using NUnit.Framework;


namespace schema.binary.text;

internal class NullableGeneratorTests {
  [Test]
  public void TestNullable() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class NullableWrapper : IBinaryConvertible {
          [IntegerFormat(IntegerType.Byte)]
          public bool? Field1 { get; set; }
          public int? Field2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field1 (1 B, U8 -&gt; bool)<br/>
        ///     - 0x01: Field2 (4 B, I32)<br/>
        /// </remarks>
        public partial class NullableWrapper {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class NullableWrapper {
          public void Read(IBinaryReader br) {
            this.Field1 = br.ReadByte() != 0;
            this.Field2 = br.ReadInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class NullableWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              if (this.Field1 != null) {
                bw.MarkStartOfMember("Field1");
                bw.WriteByte((byte) (this.Field1.Value ? 1 : 0));
                bw.MarkEndOfMember();
              }
              if (this.Field2 != null) {
                bw.MarkStartOfMember("Field2");
                bw.WriteInt32(this.Field2.Value);
                bw.MarkEndOfMember();
              }
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}