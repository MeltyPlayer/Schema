using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class BitFieldTests {
  public enum RegisterMode : byte {
    IDLE = 0,
    READ = 1,
    WRITE = 2,
    DMA = 3,
  }

  public enum SignedOffsetMode : sbyte {
    NEG = -2,
    ZERO = 0,
    POS = 1,
  }

  [BitFieldSchema(IntegerType.UInt16)]
  public partial struct PacketControl : IBinaryConvertible {
    [Bits(1)]
    public partial bool Enabled { get; set; }

    [Bits(2)]
    public partial RegisterMode Mode { get; set; }

    [Bits(5)]
    public partial sbyte SignedBias { get; set; }

    [PadBits(3)]
    [Bits(5)]
    public partial byte Channel { get; set; }

    [schema.binary.attributes.Ignore]
    public bool IsDma => this.Mode == RegisterMode.DMA;
  }

  [BitFieldSchema(IntegerType.Byte, BitOrder.MsbFirst)]
  public partial struct MsbPackedByte : IBinaryConvertible {
    [Bits(3)]
    public partial byte Top { get; set; }

    [Bits(1)]
    public partial bool MiddleFlag { get; set; }

    [Bits(4)]
    public partial byte Bottom { get; set; }
  }

  [BitFieldSchema(IntegerType.UInt32, AllowUnusedBits = true)]
  public partial struct HardwareStatusReg : IBinaryConvertible {
    [Bits(0, 1)]
    public partial bool Ready { get; set; }

    [Bits(4, 3)]
    public partial SignedOffsetMode OffsetMode { get; set; }

    [Bits(16, 12)]
    public partial short SignedSample { get; set; }

    [Bits(31, 1)]
    public partial bool ErrorFlag { get; set; }
  }

  [BitFieldSchema(IntegerType.UInt64, AllowUnusedBits = true)]
  public partial struct WideBitField64 : IBinaryConvertible {
    [Bits(0, 40)]
    public partial ulong Address40 { get; set; }

    [Bits(40, 20)]
    public partial int SignedDelta20 { get; set; }
  }

  [BinarySchema]
  public partial class ParentWithBitField : IBinaryConvertible {
    public PacketControl Control { get; set; }

    [ElementCount(2)]
    public MsbPackedByte[] Flags { get; set; } = [];
  }

  [Test]
  public async Task TestLsbSignExtensionPadBitsAndEnumRoundTrip() {
    Assert.AreEqual(2, PacketControl.SCHEMA_SIZE);
    Assert.AreEqual(4, ParentWithBitField.SCHEMA_SIZE);

    var ctrl = new PacketControl {
        Enabled = true,
        Mode = RegisterMode.DMA,
        SignedBias = -9,
        Channel = 21,
    };
    Assert.IsTrue(ctrl.IsDma);
    Assert.IsTrue(ctrl.Enabled);
    Assert.AreEqual(RegisterMode.DMA, ctrl.Mode);
    Assert.AreEqual(-9, ctrl.SignedBias);
    Assert.AreEqual(21, ctrl.Channel);

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    ctrl.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), Endianness.LittleEndian);
    var parsed = br.ReadNew<PacketControl>();
    Assert.AreEqual(ctrl.RawValue, parsed.RawValue);
    Assert.IsTrue(parsed.Enabled);
    Assert.AreEqual(RegisterMode.DMA, parsed.Mode);
    Assert.AreEqual(-9, parsed.SignedBias);
    Assert.AreEqual(21, parsed.Channel);
  }

  [Test]
  public void TestMsbFirstWireRepresentation() {
    var val = new MsbPackedByte {
        Top = 0b101,
        MiddleFlag = true,
        Bottom = 0b0110,
    };
    // 101_1_0110 = 0xB6
    Assert.AreEqual(0xB6, val.RawValue);
    Assert.AreEqual(0b101, val.Top);
    Assert.IsTrue(val.MiddleFlag);
    Assert.AreEqual(0b0110, val.Bottom);
  }

  [Test]
  public async Task TestSparseAnd64BitAndCompositionRoundTrip() {
    var reg = new HardwareStatusReg {
        Ready = true,
        OffsetMode = SignedOffsetMode.NEG,
        SignedSample = -1024,
        ErrorFlag = true,
    };
    Assert.IsTrue(reg.Ready);
    Assert.AreEqual(SignedOffsetMode.NEG, reg.OffsetMode);
    Assert.AreEqual(-1024, reg.SignedSample);
    Assert.IsTrue(reg.ErrorFlag);

    var w64 = new WideBitField64 {
        Address40 = 0xAB_CDEF_0123UL,
        SignedDelta20 = -12345,
    };
    Assert.AreEqual(0xAB_CDEF_0123UL, w64.Address40);
    Assert.AreEqual(-12345, w64.SignedDelta20);

    var parent = new ParentWithBitField {
        Control = new PacketControl {
            Enabled = true,
            Mode = RegisterMode.WRITE,
            SignedBias = -1,
            Channel = 3,
        },
        Flags = [
            new MsbPackedByte { Top = 1, MiddleFlag = false, Bottom = 2 },
            new MsbPackedByte { Top = 7, MiddleFlag = true, Bottom = 15 },
        ],
    };

    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    parent.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    Assert.AreEqual(4, bytes.Length);
    using var br = new SchemaBinaryReader(new MemoryStream(bytes), Endianness.BigEndian);
    var parsed = br.ReadNew<ParentWithBitField>();

    Assert.AreEqual(parent.Control.RawValue, parsed.Control.RawValue);
    Assert.AreEqual(-1, parsed.Control.SignedBias);
    Assert.AreEqual(0xFF, parsed.Flags[1].RawValue);
  }

  public enum DefaultIntEnum2Bit { Zero = 0, One = 1, Two = 2, Three = 3 }
  public enum DefaultIntEnum1Bit { Off = 0, On = 1 }
  public enum Full32SignedEnum : int { Min = int.MinValue, Max = int.MaxValue }

  [BitFieldSchema(IntegerType.UInt32)]
  [Endianness(Endianness.BigEndian)]
  public partial struct ModernEnumBitField : IBinaryConvertible {
    [Bits(1)]
    public partial DefaultIntEnum1Bit Flag1 { get; set; }

    [Bits(2)]
    public partial DefaultIntEnum2Bit Mode2 { get; init; }

    [Bits(3, SignExtend = true)]
    public partial DefaultIntEnum2Bit SignedMode3 { get; private set; }

    [Bits(26)]
    public partial uint Rest { get; internal set; }

    public ModernEnumBitField(DefaultIntEnum2Bit mode2, DefaultIntEnum2Bit signedMode3) {
      this.Mode2 = mode2;
      this.SignedMode3 = signedMode3;
    }
  }

  [BitFieldSchema(IntegerType.UInt32)]
  public partial struct Full32EnumBitField : IBinaryConvertible {
    [Bits(32)]
    public partial Full32SignedEnum Full { get; set; }
  }

  [Test]
  public async Task TestDefaultIntEnumsAccessorsAndFullWidthEnumRoundTrip() {
    var bf = new ModernEnumBitField(DefaultIntEnum2Bit.Three, (DefaultIntEnum2Bit) (-1)) {
        Flag1 = DefaultIntEnum1Bit.On,
        Rest = 0x123456,
    };

    Assert.AreEqual(DefaultIntEnum1Bit.On, bf.Flag1);
    Assert.AreEqual(DefaultIntEnum2Bit.Three, bf.Mode2);
    Assert.AreEqual((DefaultIntEnum2Bit) (-1), bf.SignedMode3);
    await BinarySchemaAssert.WritesAndReadsIdentically(bf);

    var full = new Full32EnumBitField { Full = Full32SignedEnum.Min };
    Assert.AreEqual(Full32SignedEnum.Min, full.Full);
    await BinarySchemaAssert.WritesAndReadsIdentically(full);
  }

  [BitFieldSchema(IntegerType.UInt64)]
  [Endianness(Endianness.LittleEndian)]
  public partial struct PackedFloatChannels64 : IBinaryConvertible {
    [Bits(10)]
    public partial float Unorm10 { get; set; }

    [Bits(10, SignExtend = true)]
    public partial float Snorm10 { get; set; }

    [Bits(12)]
    [FixedPoint(1, 3, 8)]
    public partial float FixedQ1_3_8 { get; set; }

    [Bits(16)]
    [FixedPoint(0, 8, 8)]
    public partial double DoubleQ8_8 { get; set; }

    [Bits(16)]
    public partial System.Half NormalizedHalf { get; set; }
  }

  [Test]
  public async Task TestFloatAndFixedPointBitFieldRoundTrip() {
    var bf = new PackedFloatChannels64 {
        Unorm10 = 1f,
        Snorm10 = -0.5f,
        FixedQ1_3_8 = -3.25f,
        DoubleQ8_8 = 42.5,
        NormalizedHalf = (System.Half) 0.5f,
    };

    Assert.That(bf.Unorm10, Is.EqualTo(1f).Within(1e-3f));
    Assert.That(bf.Snorm10, Is.EqualTo(-0.5f).Within(2e-3f));
    Assert.That(bf.FixedQ1_3_8, Is.EqualTo(-3.25f).Within(1e-3f));
    Assert.That(bf.DoubleQ8_8, Is.EqualTo(42.5).Within(1e-3));
    Assert.That((float) bf.NormalizedHalf, Is.EqualTo(0.5f).Within(1e-4f));

    await BinarySchemaAssert.WritesAndReadsIdentically(bf);
  }

  [BitFieldSchema(IntegerType.UInt24)]
  [Endianness(Endianness.BigEndian)]
  public partial struct Packed24BigEndian : IBinaryConvertible {
    [Bits(1)]
    public partial bool Flag { get; set; }

    [Bits(11, SignExtend = true)]
    public partial int SignedVal { get; set; }

    [Bits(12)]
    public partial ushort UnsignedVal { get; set; }
  }

  [BinarySchema]
  public partial class ParentWithBitField24 : IBinaryConvertible {
    public byte Header { get; set; }
    public Packed24BigEndian Bf24 { get; set; }
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestUInt24BitFieldStandaloneAndEmbeddedSpanRoundTrip(
      Endianness streamEndianness) {
    var bf = new Packed24BigEndian {
        Flag = true,
        SignedVal = -321,
        UnsignedVal = 0xABC,
    };

    await BinarySchemaAssert.WritesAndReadsIdentically(bf, streamEndianness);

    var parent = new ParentWithBitField24 {
        Header = 0x42,
        Bf24 = bf,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(parent, streamEndianness);

#if NET8_0_OR_GREATER
    var serialized = SchemaSerializer.ToArray(parent, streamEndianness);
    var decoded = SchemaSerializer.Deserialize<ParentWithBitField24>(
        serialized,
        streamEndianness);
    Assert.AreEqual(0x42, decoded.Header);
    Assert.IsTrue(decoded.Bf24.Flag);
    Assert.AreEqual(-321, decoded.Bf24.SignedVal);
    Assert.AreEqual((ushort) 0xABC, decoded.Bf24.UnsignedVal);
#endif
  }

  [BitFieldSchema(IntegerType.UInt64)]
  [Endianness(Endianness.BigEndian)]
  public partial struct PackedSigned64 : IBinaryConvertible {
    [Bits(40, SignExtend = true)]
    public partial long Signed40 { get; set; }

    [Bits(24)]
    public partial uint Rest24 { get; set; }
  }

  [BitFieldSchema(IntegerType.UInt16)]
  [Endianness(Endianness.BigEndian)]
  public partial struct PackedSigned16 : IBinaryConvertible {
    [Bits(6, SignExtend = true)]
    public partial sbyte Low6 { get; set; }

    [Bits(10)]
    public partial ushort High10 { get; set; }
  }

  [Test]
  public async Task TestSigned16And64BigEndianAndSignExtendOver32BitsRoundTrip() {
    var bf64 = new PackedSigned64 { Signed40 = -123456789012L, Rest24 = 0x123456u };
    Assert.AreEqual(-123456789012L, bf64.Signed40);
    await BinarySchemaAssert.WritesAndReadsIdentically(bf64, Endianness.LittleEndian);

    var bf16 = new PackedSigned16 { Low6 = -17, High10 = 777 };
    Assert.AreEqual(-17, bf16.Low6);
    await BinarySchemaAssert.WritesAndReadsIdentically(bf16, Endianness.LittleEndian);
  }
}

