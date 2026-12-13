using NUnit.Framework;


namespace schema.binary.text;

internal class PositionScopeGeneratorTests {
  [Test]
  public void TestLocalSpace() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        [BasePosition]
        public partial class PositionScopeWrapper : IBinaryConvertible {
          public byte Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x1 (1 byte)<br/>
        ///   BasePosition<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Value (1 B, U8)<br/>
        /// </remarks>
        public partial class PositionScopeWrapper {
          public const int SCHEMA_SIZE = 0x1;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class PositionScopeWrapper {
          public void Read(IBinaryReader br) {
            br.PushBasePosition();
            this.Value = br.ReadByte();
            br.PopBasePosition();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class PositionScopeWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.PushBasePosition();
              bw.MarkStartOfMember("Value");
              bw.WriteByte(this.Value);
              bw.MarkEndOfMember();
              bw.PopBasePosition();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}