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

  [BitField(SchemaIntegerType.UInt16)]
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

  [BitField(SchemaIntegerType.Byte, BitOrder.MsbFirst)]
  public partial struct MsbPackedByte : IBinaryConvertible {
    [Bits(3)]
    public partial byte Top { get; set; }

    [Bits(1)]
    public partial bool MiddleFlag { get; set; }

    [Bits(4)]
    public partial byte Bottom { get; set; }
  }

  [BitField(SchemaIntegerType.UInt32, AllowUnusedBits = true)]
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

  [BitField(SchemaIntegerType.UInt64, AllowUnusedBits = true)]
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
}

