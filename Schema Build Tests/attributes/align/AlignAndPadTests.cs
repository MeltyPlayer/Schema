using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;


namespace schema.binary.align;

internal partial class AlignAndPadTests {
  [BinarySchema]
  [BasePositionScope]
  [PadEnd(2)]
  [AlignEnd(4)]
  public partial class AlignEndAndPadEndModel : IBinaryConvertible {
    public byte Alignment { get; set; }

    [AlignEnd(4)]
    public byte First { get; set; }

    [AlignEnd(nameof(Alignment))]
    [PadEnd(3)]
    public byte Second { get; set; }

    [If(IntegerType.Byte)]
    [PadEnd(2)]
    public byte? OptionalValue { get; set; }
  }

  [Test]
  public async Task TestAlignEndAndPadEndPresentRoundTrip() {
    var model = new AlignEndAndPadEndModel {
        Alignment = 4,
        First = 0x11,
        Second = 0x22,
        OptionalValue = 0x33,
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Alignment (1) + First (1) + align4 (2) = 4
    // Second (1) + pad3 (3) = 8 (align4 already aligned)
    // OptionalValue: flag (1) + value (1) + pad2 (2) = 12
    // container PadEnd(2) -> 14, container AlignEnd(4) -> 16
    Assert.AreEqual(16, bytes.Length);
    await BinarySchemaAssert.WritesAndReadsIdentically(model);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<AlignEndAndPadEndModel>();
    Assert.AreEqual(model.Alignment, read.Alignment);
    Assert.AreEqual(model.First, read.First);
    Assert.AreEqual(model.Second, read.Second);
    Assert.AreEqual(model.OptionalValue, read.OptionalValue);
  }

  [Test]
  public async Task TestAlignEndAndPadEndNullRoundTrip() {
    var model = new AlignEndAndPadEndModel {
        Alignment = 4,
        First = 0x11,
        Second = 0x22,
        OptionalValue = null,
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Alignment (1) + First (1) + align4 (2) = 4
    // Second (1) + pad3 (3) = 8
    // OptionalValue: flag (1) -> 9 (PadEnd(2) skipped when null)
    // container PadEnd(2) -> 11, container AlignEnd(4) -> 12
    Assert.AreEqual(12, bytes.Length);
    await BinarySchemaAssert.WritesAndReadsIdentically(model);
  }

  [BinarySchema]
  [PadEnd(2, FillByte = 0xEE)]
  [AlignEnd(4, FillByte = 0xDD)]
  public partial class FillByteModel : IBinaryConvertible {
    public byte Header { get; set; }

    [AlignStart(4, FillByte = 0xAA)]
    public byte AfterAlign { get; set; }

    [PadStart(2, FillByte = 0xBB)]
    [PadEnd(1, FillByte = 0xCC)]
    public byte Middle { get; set; }
  }

  [Test]
  public async Task TestFillBytesOnAlignAndPadRoundTrip() {
    var model = new FillByteModel {
        Header = 0x11,
        AfterAlign = 0x22,
        Middle = 0x33,
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 0: 0x11 (Header)
    // 1..4: 0xAA, 0xAA, 0xAA (AlignStart 4)
    // 4: 0x22 (AfterAlign)
    // 5..7: 0xBB, 0xBB (PadStart 2)
    // 7: 0x33 (Middle)
    // 8: 0xCC (PadEnd 1)
    // 9..11: 0xEE, 0xEE (container PadEnd 2)
    // 11..12: 0xDD (container AlignEnd 4)
    CollectionAssert.AreEqual(
        new byte[] { 0x11, 0xAA, 0xAA, 0xAA, 0x22, 0xBB, 0xBB, 0x33, 0xCC, 0xEE, 0xEE, 0xDD },
        bytes);
    await BinarySchemaAssert.WritesAndReadsIdentically(model);
  }

  [BinarySchema]
  [AlignEnd(nameof(Alignment))]
  public partial class ContainerMemberAlignEndModel : IBinaryConvertible {
    public int Alignment { get; set; }

    [AlignEnd(nameof(SelfAlign))]
    public ushort SelfAlign { get; set; }

    public byte Tail { get; set; }
  }

  [Test]
  public async Task TestContainerAndSelfMemberAlignEndRoundTrip() {
    var model = new ContainerMemberAlignEndModel {
        Alignment = 16,
        SelfAlign = 4,
        Tail = 0x5A,
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Alignment (4) + SelfAlign (2) + align4 (2) = 8 + Tail (1) = 9 -> align16 = 16
    Assert.AreEqual(16, bytes.Length);
    await BinarySchemaAssert.WritesAndReadsIdentically(model);
  }

  [Test]
  public async Task TestStrictValidationOptionsOnGeneratedPaddingAndAlign() {
    var model = new FillByteModel {
        Header = 0x11,
        AfterAlign = 0x22,
        Middle = 0x33,
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using (var strictOk = new SchemaBinaryReader(bytes, SchemaValidationOptions.Strict)) {
      var read = strictOk.ReadNew<FillByteModel>();
      Assert.AreEqual(0x11, read.Header);
      Assert.AreEqual(0x22, read.AfterAlign);
      Assert.AreEqual(0x33, read.Middle);
    }

    // Mutate an AlignStart(4, FillByte = 0xAA) byte at index 1.
    var corruptAlign = (byte[]) bytes.Clone();
    corruptAlign[1] = 0x00;
    using (var strictFail = new SchemaBinaryReader(corruptAlign, SchemaValidationOptions.Strict)) {
      Assert.Throws(
          Is.InstanceOf<System.Exception>(),
          () => strictFail.ReadNew<FillByteModel>());
    }

    // Mutate PadEnd(2, FillByte = 0xEE) byte at index 9.
    var corruptPad = (byte[]) bytes.Clone();
    corruptPad[9] = 0x00;
    using (var strictFailPad = new SchemaBinaryReader(corruptPad, SchemaValidationOptions.Strict)) {
      Assert.Throws(
          Is.InstanceOf<System.Exception>(),
          () => strictFailPad.ReadNew<FillByteModel>());
    }
  }

  [BinarySchema]
  public partial class WriteLogicAndPadStartTarget : IBinaryConvertible {
    public ushort First { get; set; }

    [PadStart(4)]
    [Ignore]
    private byte unusedMarker_;

    [PadStart(3)]
    public byte Second { get; set; }

    [Ignore]
    public byte ExtraTag { get; set; }

    [RLogic]
    private void ReadExtra_(IBinaryReader br) => this.ExtraTag = br.ReadByte();

    [WLogic]
    private void WriteExtra_(IBinaryWriter bw) => bw.WriteByte(this.ExtraTag);
  }

  [Test]
  public async Task TestWriteLogicAndPadStartRoundTrip() {
    var src = new WriteLogicAndPadStartTarget {
        First = 0x1122,
        Second = 0x33,
        ExtraTag = 0x77,
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 2 bytes First + 3 zero bytes + 1 byte Second + 1 byte ExtraTag = 7 bytes
    Assert.AreEqual(7, bytes.Length);
    CollectionAssert.AreEqual(new byte[] { 0, 0, 0 }, bytes[2..5]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<WriteLogicAndPadStartTarget>();
    Assert.AreEqual(0x1122, dst.First);
    Assert.AreEqual(0x33, dst.Second);
    Assert.AreEqual(0x77, dst.ExtraTag);
  }
}
