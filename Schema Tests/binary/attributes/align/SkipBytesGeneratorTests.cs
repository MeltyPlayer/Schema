using NUnit.Framework;


namespace schema.binary.attributes;

internal class SkipBytesGeneratorTests {
  [Test]
  public void TestSkipBytes() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public ushort Field1 { get; set; }

          [SkipBytes(4)]
          public uint Field2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xA<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field1: 0x0<br/>
        ///     - Field2: 0x6<br/>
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
            br.Position += 4;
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
}

