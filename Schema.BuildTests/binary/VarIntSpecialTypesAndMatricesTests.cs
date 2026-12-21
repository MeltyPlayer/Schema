using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class VarIntSpecialTypesAndMatricesTests {
  [BinarySchema]
  public partial class VarIntPacket : IBinaryConvertible {
    [IntegerFormat(IntegerType.ULeb128)]
    public ulong UnsignedLeb { get; set; }

    [IntegerFormat(IntegerType.SLeb128)]
    public long SignedLeb { get; set; }

    [IntegerFormat(IntegerType.Vlq)]
    public ulong MidiVlq { get; set; }

    [ElementCount(IntegerType.ULeb128)]
    public byte[] Bytes { get; set; } = [];
  }

  [BinarySchema]
  public partial class EncodingsPacket : IBinaryConvertible {
    [StringEncoding(TextEncoding.Latin1)]
    [NullTerminated]
    public string Latin1Text { get; set; } = "";

    [StringEncoding(TextEncoding.Windows1252)]
    [NullTerminated]
    public string Win1252Text { get; set; } = "";

    public char AsciiChar { get; set; }
  }

  [BinarySchema]
  public partial class WideAndFixedPacket : IBinaryConvertible {
    public Half HalfVal { get; set; }
    public decimal DecimalVal { get; set; }
    public Int128 Signed128 { get; set; }
    public UInt128 Unsigned128 { get; set; }

    [FixedPoint(1, 31, 32)]
    public double Fixed64 { get; set; }

    [ElementCount(2)]
    [FixedPoint(1, 7, 8)]
    public List<float> FixedList { get; } = [];
  }

  [BinarySchema]
  public partial class MemoryAndMultiDimPacket : IBinaryConvertible {
    [ElementCount(3)]
    public Memory<int> IntMem { get; set; }

    [ElementCount(2)]
    public ReadOnlyMemory<ushort> ShortRoMem { get; set; }

    public int[,] Grid { get; } = new int[2, 3];

    public byte[][] Jagged { get; } = [new byte[2], new byte[3]];
  }

  [BinarySchema]
  public partial class ColumnMajorMatricesPacket : IBinaryConvertible {
    [ColumnMajor]
    public Matrix4x4 Mat4 { get; set; }

    [ColumnMajor]
    public Matrix3x2 Mat3x2 { get; set; }

    [ElementCount(2)]
    [ColumnMajor]
    public Matrix4x4[] MatArray { get; set; } = [];
  }

  [Test]
  public async Task TestVarIntRoundTripAndEdgeCases() {
    ulong[] uValues = [0, 1, 127, 128, 16383, 16384, 0x123456789ABCUL, ulong.MaxValue];
    long[] sValues = [0, 1, -1, 63, -64, 64, -65, long.MinValue, long.MaxValue];

    for (var i = 0; i < uValues.Length; ++i) {
      var pkt = new VarIntPacket {
          UnsignedLeb = uValues[i],
          SignedLeb = sValues[i % sValues.Length],
          MidiVlq = uValues[i],
          Bytes = [0xAA, 0xBB, (byte) i],
      };

      var bw = new SchemaBinaryWriter();
      pkt.Write(bw);
      var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

      using var br = new SchemaBinaryReader(new MemoryStream(bytes));
      var parsed = br.ReadNew<VarIntPacket>();

      Assert.AreEqual(pkt.UnsignedLeb, parsed.UnsignedLeb);
      Assert.AreEqual(pkt.SignedLeb, parsed.SignedLeb);
      Assert.AreEqual(pkt.MidiVlq, parsed.MidiVlq);
      CollectionAssert.AreEqual(pkt.Bytes, parsed.Bytes);
      Assert.AreEqual(bytes.Length, br.Position);
    }
  }

  [Test]
  public async Task TestLatin1Windows1252AndAsciiCharAlignment() {
    var pkt = new EncodingsPacket {
        Latin1Text = "Héllo ÿ",
        Win1252Text = "Price €10™",
        AsciiChar = 'é',
    };

    var bw = new SchemaBinaryWriter();
    pkt.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var parsed = br.ReadNew<EncodingsPacket>();

    Assert.AreEqual(pkt.Latin1Text, parsed.Latin1Text);
    Assert.AreEqual(pkt.Win1252Text, parsed.Win1252Text);
    Assert.AreEqual('?', parsed.AsciiChar);

    // Non-ASCII bytes > 0x7F read via ReadChar() now match Encoding.ASCII ('?').
    using var rawBr = new SchemaBinaryReader(new MemoryStream([0x80, 0xFF, (byte) 'Z']));
    Assert.AreEqual('?', rawBr.ReadChar());
    Assert.AreEqual('?', rawBr.ReadChar());
    Assert.AreEqual('Z', rawBr.ReadChar());
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestHalfDecimalInt128UInt128And64BitFixedPointRoundTrip(
      Endianness endianness) {
    Assert.AreEqual(62, WideAndFixedPacket.SCHEMA_SIZE);
    var src = new WideAndFixedPacket {
        HalfVal = (Half) 1.5f,
        DecimalVal = 123456789.0123456789m,
        Signed128 = -new Int128(0x0123456789ABCDEF, 0xFEDCBA9876543210),
        Unsigned128 = new UInt128(0x1122334455667788, 0x99AABBCCDDEEFF00),
        Fixed64 = -42.25,
    };
    src.FixedList.Add(3.5f);
    src.FixedList.Add(-1.25f);

    var bw = new SchemaBinaryWriter(endianness);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), endianness);
    var dst = br.ReadNew<WideAndFixedPacket>();

    Assert.AreEqual(src.HalfVal, dst.HalfVal);
    Assert.AreEqual(src.DecimalVal, dst.DecimalVal);
    Assert.AreEqual(src.Signed128, dst.Signed128);
    Assert.AreEqual(src.Unsigned128, dst.Unsigned128);
    Assert.AreEqual(src.Fixed64, dst.Fixed64, 1e-6);
    Assert.AreEqual(src.FixedList[0], dst.FixedList[0], 0.01f);
    Assert.AreEqual(src.FixedList[1], dst.FixedList[1], 0.01f);
  }

  [Test]
  public async Task TestMemoryAndMultiDimAndJaggedRoundTrip() {
    var src = new MemoryAndMultiDimPacket {
        IntMem = new[] { 10, 20, 30 },
        ShortRoMem = new ushort[] { 400, 500 },
    };
    src.Grid[0, 0] = 1;
    src.Grid[0, 1] = 2;
    src.Grid[0, 2] = 3;
    src.Grid[1, 0] = 4;
    src.Grid[1, 1] = 5;
    src.Grid[1, 2] = 6;
    src.Jagged[0][0] = 0x11;
    src.Jagged[0][1] = 0x22;
    src.Jagged[1][0] = 0x33;
    src.Jagged[1][1] = 0x44;
    src.Jagged[1][2] = 0x55;

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), Endianness.LittleEndian);
    var dst = br.ReadNew<MemoryAndMultiDimPacket>();

    CollectionAssert.AreEqual(src.IntMem.ToArray(), dst.IntMem.ToArray());
    CollectionAssert.AreEqual(src.ShortRoMem.ToArray(), dst.ShortRoMem.ToArray());
    CollectionAssert.AreEqual(src.Grid, dst.Grid);
    CollectionAssert.AreEqual(src.Jagged[0], dst.Jagged[0]);
    CollectionAssert.AreEqual(src.Jagged[1], dst.Jagged[1]);
  }

  [Test]
  public async Task TestColumnMajorMatricesRoundTripAndWireLayout() {
    var mat4 = new Matrix4x4(
        1, 2, 3, 4,
        5, 6, 7, 8,
        9, 10, 11, 12,
        13, 14, 15, 16);
    var mat3x2 = new Matrix3x2(
        1, 2,
        3, 4,
        5, 6);

    var src = new ColumnMajorMatricesPacket {
        Mat4 = mat4,
        Mat3x2 = mat3x2,
        MatArray = [mat4, Matrix4x4.Identity],
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Check first float column of Mat4 in stream is column 0: [1, 5, 9, 13]
    using (var rawBr = new SchemaBinaryReader(new MemoryStream(bytes), Endianness.LittleEndian)) {
      var col0 = rawBr.ReadSingles(4);
      CollectionAssert.AreEqual(new[] { 1f, 5f, 9f, 13f }, col0);
    }

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), Endianness.LittleEndian);
    var dst = br.ReadNew<ColumnMajorMatricesPacket>();

    Assert.AreEqual(src.Mat4, dst.Mat4);
    Assert.AreEqual(src.Mat3x2, dst.Mat3x2);
    Assert.AreEqual(src.MatArray[0], dst.MatArray[0]);
    Assert.AreEqual(src.MatArray[1], dst.MatArray[1]);
  }

  [BinarySchema]
  public partial class ZigZagPacket : IBinaryConvertible {
    [NumberFormat(NumberType.ZigZag32)]
    public int SignedDelta32 { get; set; }

    [IntegerFormat(IntegerType.ZigZag64)]
    public long SignedDelta64 { get; set; }

    [IntegerFormat(IntegerType.ZigZag32)]
    [ElementCount(IntegerType.Byte)]
    public int[] Values { get; set; } = [];
  }

  [Test]
  public async Task TestZigZagPacketRoundTrip() {
    var model = new ZigZagPacket {
        SignedDelta32 = -123456,
        SignedDelta64 = long.MinValue,
        Values = [0, -1, 1, -2, 2, int.MinValue, int.MaxValue],
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    Assert.AreEqual(0x80, bytes[0] & 0x80);
    await BinarySchemaAssert.WritesAndReadsIdentically(model);
  }
}
