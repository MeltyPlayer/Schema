using NUnit.Framework;


namespace schema.binary.attributes;

internal class ReadLogicAttributeTests {
  [Test]
  public void TestAttribute() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public byte Field1 { get; set; }
      
          [RLogic]
          public void Method(IBinaryReader br) {}
      
          public byte Field2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field1 (1 B, U8)<br/>
        ///     - 0x01: Method (method)<br/>
        ///     - (indeterminate): Field2 (1 B, U8)<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Field1 = br.ReadByte();
            this.Method(br);
            this.Field2 = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field1");
              bw.WriteByte(this.Field1);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field2");
              bw.WriteByte(this.Field2);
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