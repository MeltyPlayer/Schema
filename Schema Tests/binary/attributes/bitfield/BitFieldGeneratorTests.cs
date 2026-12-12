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

    var reservedRaw = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Byte, AllowUnusedBits = true)]
        public partial struct BadReserved {
          [Bits(1)]
          public partial bool RawValue { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        reservedRaw.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_RESERVED_MEMBER_NAME_RULE.DiagnosticDescriptor);

    var readonlyStruct = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitField(SchemaIntegerType.Byte)]
        public readonly partial struct BadReadonly {
          [Bits(8)]
          public partial byte Value { get; init; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readonlyStruct.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_CANNOT_BE_READONLY_RULE.DiagnosticDescriptor);

    var combinedAttrs = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BitField(SchemaIntegerType.Byte)]
        public partial struct BadCombined : IBinaryConvertible {
          [Bits(8)]
          public partial byte Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        combinedAttrs.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_CANNOT_COMBINE_WITH_BINARY_SCHEMA_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDefaultIntEnumAccessorModifiersEndianTryFinallyAndSignExtend() {
    BinarySchemaTestUtil.AssertBitFieldGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum Mode2 { A = 0, B = 1, C = 2, D = 3 }
        public enum Flag1 { Off = 0, On = 1 }

        [BitField(SchemaIntegerType.UInt32)]
        [Endianness(Endianness.BigEndian)]
        public partial struct AccessorBitField : IBinaryConvertible {
          [Bits(1)]
          public partial Flag1 SingleBitEnum { get; private set; }

          [Bits(2)]
          public partial Mode2 TwoBitEnum { readonly get; init; }

          [Bits(3, SignExtend = true)]
          public partial Mode2 ExplicitSignedEnum { get; internal set; }

          [Bits(26)]
          public partial int Remaining { get; set; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial struct AccessorBitField {
          public const int SCHEMA_SIZE = 0x4;
          
          public uint RawValue { get; set; }
          
          public partial Flag1 SingleBitEnum {
            get => unchecked((Flag1) (this.RawValue & 0x1u));
            private set => this.RawValue = unchecked((uint) ((this.RawValue & ~0x1u) | (((uint) (int) value) & 0x1u)));
          }
          
          public partial Mode2 TwoBitEnum {
            readonly get => unchecked((Mode2) ((this.RawValue >> 1) & 0x3u));
            init => this.RawValue = unchecked((uint) ((this.RawValue & ~0x6u) | ((((uint) (int) value) & 0x3u) << 1)));
          }
          
          public partial Mode2 ExplicitSignedEnum {
            get => unchecked((Mode2) (int) (((int) ((this.RawValue >> 3) & 0x7u) << 29) >> 29));
            internal set => this.RawValue = unchecked((uint) ((this.RawValue & ~0x38u) | ((((uint) (int) value) & 0x7u) << 3)));
          }
          
          public partial int Remaining {
            get => (((int) ((this.RawValue >> 6) & 0x3FFFFFFu) << 6) >> 6);
            set => this.RawValue = unchecked((uint) ((this.RawValue & ~0xFFFFFFC0u) | ((((uint) value) & 0x3FFFFFFu) << 6)));
          }
          
          public void Read(IBinaryReader br) {
            br.PushContainerEndianness(Endianness.BigEndian);
            try {
              this.RawValue = br.ReadUInt32();
            }
            finally {
              br.PopEndianness();
            }
          }
          
          public void Write(IBinaryWriter bw) {
            bw.PushContainerEndianness(Endianness.BigEndian);
            try {
              bw.WriteUInt32(this.RawValue);
            }
            finally {
              bw.PopEndianness();
            }
          }
        }

        """);
  }
}
