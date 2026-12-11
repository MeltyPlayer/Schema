using NUnit.Framework;


namespace schema.binary.attributes;

internal class PadEndGeneratorTests {
  [Test]
  public void TestMemberAndContainerPadEnd() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [PadEnd(2)]
        public partial class Wrapper : IBinaryConvertible {
          [PadEnd(3)]
          public ushort Field1 { get; set; }

          public uint Field2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xB<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field1: 0x0<br/>
        ///     - Field2: 0x5<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0xB;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Field1 = br.ReadUInt16();
            br.Position += 3;
            this.Field2 = br.ReadUInt32();
            br.Position += 2;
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
              bw.WriteUInt16(this.Field1);
              bw.MarkEndOfMember();
              bw.WriteZeros(3);
              bw.MarkStartOfMember("Field2");
              bw.WriteUInt32(this.Field2);
              bw.MarkEndOfMember();
              bw.WriteZeros(2);
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}

