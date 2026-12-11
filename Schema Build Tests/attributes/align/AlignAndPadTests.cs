using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;


namespace schema.binary.align;

internal partial class AlignAndPadTests {
  [BinarySchema]
  [PositionOrigin]
  [PadEnd(2)]
  [AlignEnd(4)]
  public partial class AlignEndAndPadEndModel : IBinaryConvertible {
    public byte Alignment { get; set; }

    [AlignEnd(4)]
    public byte First { get; set; }

    [AlignEnd(nameof(Alignment))]
    [PadEnd(3)]
    public byte Second { get; set; }

    [If(SchemaIntegerType.Byte)]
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
}
