using System.Linq;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class DynamicAndBomEndiannessTests {
  [Test]
  public void TestContainerBomEndiannessCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BomEndianness]
        public partial class BomFile : IBinaryConvertible {
          public uint Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x6 (6 bytes)<br/>
        ///   Endianness: BOM (0xFEFF)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: [BOM] (2 B, 0xFEFF)<br/>
        ///     - 0x02: Value (4 B, U32)<br/>
        /// </remarks>
        public partial class BomFile {
          public const int SCHEMA_SIZE = 0x6;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class BomFile {
          public void Read(IBinaryReader br) {
            br.PushContainerEndianness(br.ReadBom());
            this.Value = br.ReadUInt32();
            br.PopEndianness();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class BomFile {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              {
                var _bomEndianness = bw.Endianness;
                bw.WriteBom(_bomEndianness);
                bw.PushContainerEndianness(_bomEndianness);
                bw.MarkStartOfMember("Value");
                bw.WriteUInt32(this.Value);
                bw.MarkEndOfMember();
                bw.PopEndianness();
              }
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestDynamicSelfHeaderMemberEndiannessCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Endianness(nameof(Order))]
        public partial class HeaderSwitchedFile : IBinaryConvertible {
          [BomEndianness]
          public Endianness Order { get; set; }

          public uint Body { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x6 (6 bytes)<br/>
        ///   Endianness: Order<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Order (2 B, BOM (0xFEFF))<br/>
        ///     - 0x02: Body (4 B, U32)<br/>
        /// </remarks>
        public partial class HeaderSwitchedFile {
          public const int SCHEMA_SIZE = 0x6;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class HeaderSwitchedFile {
          public void Read(IBinaryReader br) {
            this.Order = br.ReadBom();
            br.PushContainerEndianness(this.Order);
            this.Body = br.ReadUInt32();
            br.PopEndianness();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class HeaderSwitchedFile {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Order");
              bw.WriteBom(this.Order);
              bw.MarkEndOfMember();
              bw.PushContainerEndianness(this.Order);
              bw.MarkStartOfMember("Body");
              bw.WriteUInt32(this.Body);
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

  [Test]
  public void TestDynamicAndBomEndiannessDiagnostics() {
    var bomConflict = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BigEndian]
        [BomEndianness]
        public partial class BadConflict { }
        """);
    Assert.That(
        bomConflict.Select(d => d.Id),
        Does.Contain(EndiannessValidator.CONFLICTING_ENDIANNESS_RULE.DiagnosticDescriptor.Id));

    var palindromeBom = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BomEndianness(0x4D4D)]
        public partial class BadPalindrome { }
        """);
    Assert.That(
        palindromeBom.Select(d => d.Id),
        Does.Contain(EndiannessValidator.BOM_INVALID_VALUE_RULE.DiagnosticDescriptor.Id));

    var badTarget = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Endianness(nameof(Version))]
        public partial class BadDynType {
          public int Version { get; set; }
        }
        """);
    Assert.That(
        badTarget.Select(d => d.Id),
        Does.Contain(EndiannessValidator.DYNAMIC_ENDIANNESS_INVALID_TARGET_RULE.DiagnosticDescriptor.Id));

    var badOrder = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadMemberOrder {
          [Endianness(nameof(After))]
          public uint Before { get; set; }
          public bool After { get; set; }
        }
        """);
    Assert.That(
        badOrder.Select(d => d.Id),
        Does.Contain(EndiannessValidator.DYNAMIC_ENDIANNESS_SELF_ORDER_RULE.DiagnosticDescriptor.Id));

    var badBitFieldDyn = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte, AllowUnusedBits = true)]
        [Endianness("X")]
        public partial struct BadBitField {
          [Bits(1)]
          public partial bool Flag { get; set; }
        }
        """).DiagnosticModels;
    Assert.That(
        badBitFieldDyn.Select(d => d.Descriptor.Id),
        Does.Contain(EndiannessValidator.BITFIELD_REQUIRES_STATIC_ENDIANNESS_RULE.DiagnosticDescriptor.Id));
  }
}

