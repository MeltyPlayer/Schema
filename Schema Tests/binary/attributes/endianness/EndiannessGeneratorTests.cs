using NUnit.Framework;


namespace schema.binary.attributes;

internal class EndiannessGeneratorTests {
  [Test]
  public void TestNoEndianness() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class EndiannessWrapper : IBinaryConvertible {
          public uint Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        /// </remarks>
        public partial class EndiannessWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EndiannessWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadUInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EndiannessWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteUInt32(this.Field);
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
  public void TestEndiannessOnField() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class EndiannessWrapper : IBinaryConvertible {
        
          public uint Field1 { get; set; }
        
          [Endianness(Endianness.BigEndian)]
          public uint Field2 { get; set; }
        
          public uint Field3 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xC<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field1: 0x0<br/>
        ///     - Field2: 0x4<br/>
        ///     - Field3: 0x8<br/>
        /// </remarks>
        public partial class EndiannessWrapper {
          public const int SCHEMA_SIZE = 0xC;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EndiannessWrapper {
          public void Read(IBinaryReader br) {
            this.Field1 = br.ReadUInt32();
            br.PushMemberEndianness(Endianness.BigEndian);
            this.Field2 = br.ReadUInt32();
            br.PopEndianness();
            this.Field3 = br.ReadUInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EndiannessWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field1");
              bw.WriteUInt32(this.Field1);
              bw.MarkEndOfMember();
              bw.PushMemberEndianness(Endianness.BigEndian);
              bw.MarkStartOfMember("Field2");
              bw.WriteUInt32(this.Field2);
              bw.MarkEndOfMember();
              bw.PopEndianness();
              bw.MarkStartOfMember("Field3");
              bw.WriteUInt32(this.Field3);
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
  public void TestEndiannessOnClass() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        [Endianness(Endianness.BigEndian)]
        public partial class EndiannessWrapper : IBinaryConvertible {
          public uint Field1 { get; set; }
          public uint Field2 { get; set; }
          public uint Field3 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xC<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field1: 0x0<br/>
        ///     - Field2: 0x4<br/>
        ///     - Field3: 0x8<br/>
        /// </remarks>
        public partial class EndiannessWrapper {
          public const int SCHEMA_SIZE = 0xC;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class EndiannessWrapper {
          public void Read(IBinaryReader br) {
            br.PushContainerEndianness(Endianness.BigEndian);
            this.Field1 = br.ReadUInt32();
            this.Field2 = br.ReadUInt32();
            this.Field3 = br.ReadUInt32();
            br.PopEndianness();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EndiannessWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.PushContainerEndianness(Endianness.BigEndian);
              bw.MarkStartOfMember("Field1");
              bw.WriteUInt32(this.Field1);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field2");
              bw.WriteUInt32(this.Field2);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field3");
              bw.WriteUInt32(this.Field3);
              bw.MarkEndOfMember();
              bw.PopEndianness();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}