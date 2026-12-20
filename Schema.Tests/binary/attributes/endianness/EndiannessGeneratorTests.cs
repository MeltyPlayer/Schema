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
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (4 B, U32)<br/>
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
            bw.WriteUInt32(this.Field);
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
        ///   Size: 0xC (12 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field1 (4 B, U32)<br/>
        ///     - 0x04: Field2 (4 B, U32, [BE])<br/>
        ///     - 0x08: Field3 (4 B, U32)<br/>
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
            bw.WriteUInt32(this.Field1);
            bw.PushMemberEndianness(Endianness.BigEndian);
            bw.WriteUInt32(this.Field2);
            bw.PopEndianness();
            bw.WriteUInt32(this.Field3);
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
        ///   Size: 0xC (12 bytes)<br/>
        ///   Endianness: BigEndian<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field1 (4 B, U32)<br/>
        ///     - 0x04: Field2 (4 B, U32)<br/>
        ///     - 0x08: Field3 (4 B, U32)<br/>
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
            bw.PushContainerEndianness(Endianness.BigEndian);
            bw.WriteUInt32(this.Field1);
            bw.WriteUInt32(this.Field2);
            bw.WriteUInt32(this.Field3);
            bw.PopEndianness();
          }
        }

        """);
  }

  [Test]
  public void TestBigEndianAndLittleEndianShorthands() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BigEndian]
        public partial class EndiannessWrapper : IBinaryConvertible {
          public uint BigField { get; set; }

          [LittleEndian]
          public uint LittleField { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x8 (8 bytes)<br/>
        ///   Endianness: BigEndian<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: BigField (4 B, U32)<br/>
        ///     - 0x04: LittleField (4 B, U32, [LE])<br/>
        /// </remarks>
        public partial class EndiannessWrapper {
          public const int SCHEMA_SIZE = 0x8;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EndiannessWrapper {
          public void Read(IBinaryReader br) {
            br.PushContainerEndianness(Endianness.BigEndian);
            this.BigField = br.ReadUInt32();
            br.PushMemberEndianness(Endianness.LittleEndian);
            this.LittleField = br.ReadUInt32();
            br.PopEndianness();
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
            bw.PushContainerEndianness(Endianness.BigEndian);
            bw.WriteUInt32(this.BigField);
            bw.PushMemberEndianness(Endianness.LittleEndian);
            bw.WriteUInt32(this.LittleField);
            bw.PopEndianness();
            bw.PopEndianness();
          }
        }

        """);
  }

  [Test]
  public void TestConflictingEndiannessProducesError() {
    var src = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BigEndian]
        [LittleEndian]
        public partial class ConflictWrapper : IBinaryConvertible {
          [BigEndian]
          [Endianness(Endianness.LittleEndian)]
          public uint Field { get; set; }
        }
        """;
    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(src);
    BinarySchemaTestUtil.AssertDiagnostics(
        diagnostics,
        schema.binary.validators.EndiannessValidator.CONFLICTING_ENDIANNESS_RULE.DiagnosticDescriptor,
        schema.binary.validators.EndiannessValidator.CONFLICTING_ENDIANNESS_RULE.DiagnosticDescriptor);
  }
}