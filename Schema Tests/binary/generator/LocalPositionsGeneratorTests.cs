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
        [PositionOrigin]
        public partial class PositionScopeWrapper : IBinaryConvertible {
          public byte Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x1<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Value: 0x0<br/>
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
            br.PushPositionScope();
            this.Value = br.ReadByte();
            br.PopPositionScope();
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
              bw.PushPositionScope();
              bw.MarkStartOfMember("Value");
              bw.WriteByte(this.Value);
              bw.MarkEndOfMember();
              bw.PopPositionScope();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}