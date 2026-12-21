using NUnit.Framework;


namespace schema.binary.attributes;

internal class PadGeneratorTests {
  [Test]
  public void TestPadStart() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public ushort Field1 { get; set; }

          [PadStart(4)]
          public uint Field2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xA (10 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field1 (2 B, U16)<br/>
        ///     - 0x02: [Pad] (4 B)<br/>
        ///     - 0x06: Field2 (4 B, U32)<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0xA;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Field1 = br.ReadUInt16();
            br.SkipPadding(4);
            this.Field2 = br.ReadUInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt16(this.Field1);
            bw.WriteZeros(4);
            bw.WriteUInt32(this.Field2);
          }
        }

        """);
  }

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
        ///   Size: 0xB (11 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field1 (2 B, U16)<br/>
        ///     - 0x02: [Pad] (3 B)<br/>
        ///     - 0x05: Field2 (4 B, U32)<br/>
        ///     - 0x09: [Pad] (2 B)<br/>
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
            br.SkipPadding(3);
            this.Field2 = br.ReadUInt32();
            br.SkipPadding(2);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt16(this.Field1);
            bw.WriteZeros(3);
            bw.WriteUInt32(this.Field2);
            bw.WriteZeros(2);
          }
        }

        """);
  }
}

