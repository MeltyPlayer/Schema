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
      
          [ReadLogic]
          public void Method(IBinaryReader br) {}
      
          public byte Field2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field1: 0x0<br/>
        ///     - Method: 0x1<br/>
        ///     - Field2: (indeterminate)<br/>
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