using System.Linq;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class BitFieldGeneratorTests {
  [Test]
  public void TestLsbFirstAndSignExtensionCodegen() {
    BinarySchemaTestUtil.AssertBitFieldGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.UInt16)]
        public partial struct PacketFlags : IBinaryConvertible {
          [Bits(1)]
          public partial bool Active { get; set; }

          [Bits(5)]
          public partial sbyte Delta { get; set; }

          [PadBits(2)]
          [Bits(8)]
          public partial byte Tag { get; set; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial struct PacketFlags {
          public const int SCHEMA_SIZE = 0x2;
          
          public ushort RawValue { get; set; }
          
          public partial bool Active {
            get => ((this.RawValue & 1u) != 0);
            set => this.RawValue = value ? (ushort) (this.RawValue | 0x1u) : unchecked((ushort) (this.RawValue & ~0x1u));
          }
          
          public partial sbyte Delta {
            get => unchecked((sbyte) (((int) ((this.RawValue >> 1) & 0x1Fu) << 27) >> 27));
            set => this.RawValue = unchecked((ushort) ((this.RawValue & ~0x3Eu) | ((((uint) value) & 0x1Fu) << 1)));
          }
          
          public partial byte Tag {
            get => unchecked((byte) ((this.RawValue >> 8) & 0xFFu));
            set => this.RawValue = unchecked((ushort) ((this.RawValue & ~0xFF00u) | ((((uint) value) & 0xFFu) << 8)));
          }
          
          public void Read(IBinaryReader br) {
            this.RawValue = br.ReadUInt16();
          }
          
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt16(this.RawValue);
          }
        }

        """);
  }

  [Test]
  public void TestMsbFirstCodegen() {
    BinarySchemaTestUtil.AssertBitFieldGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Byte, BitOrder.MsbFirst)]
        public partial struct NibbleByte : IBinaryConvertible {
          [Bits(4)]
          public partial byte High { get; set; }

          [Bits(4)]
          public partial byte Low { get; set; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial struct NibbleByte {
          public const int SCHEMA_SIZE = 0x1;
          
          public byte RawValue { get; set; }
          
          public partial byte High {
            get => unchecked((byte) ((this.RawValue >> 4) & 0xFu));
            set => this.RawValue = unchecked((byte) ((this.RawValue & ~0xF0u) | ((((uint) value) & 0xFu) << 4)));
          }
          
          public partial byte Low {
            get => unchecked((byte) (this.RawValue & 0xFu));
            set => this.RawValue = unchecked((byte) ((this.RawValue & ~0xFu) | (((uint) value) & 0xFu)));
          }
          
          public void Read(IBinaryReader br) {
            this.RawValue = br.ReadByte();
          }
          
          public void Write(IBinaryWriter bw) {
            bw.WriteByte(this.RawValue);
          }
        }

        """);
  }

  [Test]
  public void TestBitFieldDiagnostics() {
    var unused = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Byte)]
        public partial struct IncompleteBits {
          [Bits(3)]
          public partial byte Low { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unused.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_UNUSED_BITS_RULE.DiagnosticDescriptor);

    var overlap = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Byte, AllowUnusedBits = true)]
        public partial struct OverlapBits {
          [Bits(0, 4)]
          public partial byte A { get; set; }

          [Bits(3, 3)]
          public partial byte B { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        overlap.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_BITS_OVERLAP_RULE.DiagnosticDescriptor);

    var badSignedBacking = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Int32)]
        public partial struct SignedBacking {
          [Bits(32)]
          public partial uint V { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badSignedBacking.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_BACKING_TYPE_INVALID_RULE.DiagnosticDescriptor);

    var bool2Bits = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Byte, AllowUnusedBits = true)]
        public partial struct BadBool {
          [Bits(2)]
          public partial bool Flag { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bool2Bits.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_BOOL_MUST_BE_ONE_BIT_RULE.DiagnosticDescriptor);

    var signed1Bit = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Byte, AllowUnusedBits = true)]
        public partial struct BadSigned {
          [Bits(1)]
          public partial sbyte SignOnly { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        signed1Bit.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_SIGNED_MUST_BE_AT_LEAST_TWO_BITS_RULE.DiagnosticDescriptor);

    var bitsOutsideBitField = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NotABitField {
          [Bits(4)]
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bitsOutsideBitField.Diagnostics,
        BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor);
  }
}
