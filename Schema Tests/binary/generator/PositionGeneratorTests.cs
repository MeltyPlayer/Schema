using NUnit.Framework;


namespace schema.binary.text;

internal class PositionGeneratorTests {
  [Test]
  public void TestPosition() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class PositionWrapper : IBinaryConvertible {
          [RPosition]
          public long Position { get; set; }
      
          public byte Value { get; set; }
      
          [RPosition]
          public long ExpectedPosition { get; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x1 (1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Position (0 B, [RPosition])<br/>
        ///     - 0x00: Value (1 B, U8)<br/>
        ///     - 0x01: ExpectedPosition (0 B, [RPosition])<br/>
        /// </remarks>
        public partial class PositionWrapper {
          public const int SCHEMA_SIZE = 0x1;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class PositionWrapper {
          public void Read(IBinaryReader br) {
            this.Position = br.Position;
            this.Value = br.ReadByte();
            br.AssertPosition(this.ExpectedPosition);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class PositionWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Position");
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Value");
              bw.WriteByte(this.Value);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("ExpectedPosition");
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