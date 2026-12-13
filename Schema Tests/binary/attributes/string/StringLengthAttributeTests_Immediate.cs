using NUnit.Framework;


namespace schema.binary.attributes;

internal partial class StringLengthAttributeTests {
  [Test]
  public void TestImmediateLengthUInt32() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [CharCount(IntegerType.UInt32)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field.Length (4 B, U32)<br/>
        ///     - 0x04: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            {
              var l = br.ReadUInt32();
              this.Field = br.ReadString(l);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteUInt32((uint) this.Field.Length);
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
  public void TestImmediateLengthByte() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [CharCount(IntegerType.Byte)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field.Length (1 B, U8)<br/>
        ///     - 0x01: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            {
              var l = br.ReadByte();
              this.Field = br.ReadString(l);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteByte((byte) this.Field.Length);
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
}