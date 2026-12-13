using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

namespace build;

public partial class RuntimeWidthsAndJaggedBuildTests {
  [BinarySchema]
  public partial class RuntimeWidthPacket : IBinaryConvertible {
    public byte Mode { get; set; }

    [schema.binary.attributes.Ignore]
    public IntegerType IntWidth
      => this.Mode == 0 ? IntegerType.Byte : IntegerType.UInt32;

    [IntegerFormat(nameof(IntWidth))]
    public uint Value { get; set; }

    [IntegerFormat(nameof(IntWidth))]
    public int SignedDelta { get; set; }

    [ElementCount(nameof(IntWidth))]
    public ushort[] Items { get; set; } = [];
  }

  [BinarySchema]
  public partial class OptionalTrailingPacket : IBinaryConvertible {
    public uint HeaderId { get; set; }

    [RIfNotEof]
    public int? TrailingValue { get; set; }
  }

  [BinarySchema]
  public partial class JaggedSequencesPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    [InnerElementCount(IntegerType.Byte)]
    public byte[][] ByteRows { get; set; } = [];

    [ElementCount(IntegerType.Byte)]
    [InnerUntilSentinel((ushort) 0xFFFF)]
    public List<List<ushort>> SentinelRows { get; } = [];

    [ElementCount(IntegerType.Byte)]
    [InnerElementCount(IntegerType.Byte)]
    [InnerNullTerminated]
    public string[][] StringGrid { get; set; } = [];

    [ElementCount(IntegerType.Byte)]
    [InnerElementCount(IntegerType.Byte)]
    [InnerCharCount(4)]
    public string[][] FixedFourCcGrid { get; set; } = [];
  }

  [Test]
  public async Task TestRuntimeWidthIntegerAndSequenceRoundTrip() {
    var narrow = new RuntimeWidthPacket {
        Mode = 0,
        Value = 200,
        SignedDelta = -12,
        Items = [10, 20, 30],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(narrow);

    var wide = new RuntimeWidthPacket {
        Mode = 1,
        Value = 0x12345678,
        SignedDelta = -500000,
        Items = [1000, 2000],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(wide);
  }

  [Test]
  public async Task TestRIfNotEofTrailingRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new OptionalTrailingPacket { HeaderId = 1, TrailingValue = 999 });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new OptionalTrailingPacket { HeaderId = 2, TrailingValue = null });
  }

  [Test]
  public async Task TestDynamicJaggedSequencesRoundTrip() {
    var src = new JaggedSequencesPacket {
        ByteRows = [
            [1, 2, 3],
            [],
            [4, 5],
        ],
        StringGrid = [
            ["alpha", "beta"],
            ["gamma"],
        ],
        FixedFourCcGrid = [["RIFF", "WAVE"], ["DATA"]],
    };
    src.SentinelRows.Add([10, 20]);
    src.SentinelRows.Add([30]);

    await BinarySchemaAssert.WritesAndReadsIdentically(src);
  }
}
