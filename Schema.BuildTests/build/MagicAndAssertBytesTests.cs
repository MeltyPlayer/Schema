using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class MagicAndAssertBytesTests {
  [BinarySchema]
  [Magic("RIFF")]
  public partial class HeaderWithMagicAndConst : IBinaryConvertible {
    public const uint FILE_FORMAT_VERSION = 7;

    public uint PayloadSize { get; set; }

    [AssertBytes(0xDE, 0xAD, 0xBE, 0xEF)]
    [Magic("FMT", Encoding = TextEncoding.Utf8, NullTerminated = true)]
    public ushort Kind { get; set; }
  }

  [BinarySchema]
  public partial class ConditionalAndPointerMagic : IBinaryConvertible {
    [WPointerTo(nameof(Target))]
    public uint TargetOffset { get; private set; }

    [If(IntegerType.Byte)]
    [Magic("FOOT")]
    public ushort? Footer { get; set; }

    [RAtPointer(nameof(TargetOffset))]
    [Magic("SUB0")]
    public SubBlock Target { get; set; } = new();
  }

  [BinarySchema]
  [Magic("BLK!")]
  public partial struct SubBlock : IBinaryConvertible {
    public ushort Value { get; set; }
  }

  [Test]
  public async Task TestMagicAndAssertBytesRoundTrip() {
    // 4 ("RIFF") + 4 (PayloadSize) + 4 (AssertBytes) + 4 ("FMT\0") + 2 (Kind) = 18 = 0x12
    Assert.AreEqual(0x12, HeaderWithMagicAndConst.SCHEMA_SIZE);
    Assert.AreEqual(0x06, SubBlock.SCHEMA_SIZE);

    var expected = new HeaderWithMagicAndConst {
        PayloadSize = 0x12345678,
        Kind = 42,
    };

    var bw = new SchemaBinaryWriter();
    expected.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    Assert.AreEqual(HeaderWithMagicAndConst.SCHEMA_SIZE, bytes.Length);
    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var actual = br.ReadNew<HeaderWithMagicAndConst>();

    Assert.AreEqual(expected.PayloadSize, actual.PayloadSize);
    Assert.AreEqual(expected.Kind, actual.Kind);
    Assert.AreEqual(bytes.Length, br.Position);
  }

  [Test]
  public void TestWrongMagicOrBytesThrowsAssertionException() {
    var wrongMagic = new byte[] {
        (byte) 'B', (byte) 'A', (byte) 'D', (byte) '!',
        1, 0, 0, 0,
        0xDE, 0xAD, 0xBE, 0xEF,
        (byte) 'F', (byte) 'M', (byte) 'T', 0,
        1, 0,
    };
    using (var br = new SchemaBinaryReader(new MemoryStream(wrongMagic))) {
      Assert.Catch<System.Exception>(() => br.ReadNew<HeaderWithMagicAndConst>());
    }

    var wrongBytes = new byte[] {
        (byte) 'R', (byte) 'I', (byte) 'F', (byte) 'F',
        1, 0, 0, 0,
        0xDE, 0xAA, 0xBE, 0xEF,
        (byte) 'F', (byte) 'M', (byte) 'T', 0,
        1, 0,
    };
    using (var br = new SchemaBinaryReader(new MemoryStream(wrongBytes))) {
      Assert.Catch<System.Exception>(() => br.ReadNew<HeaderWithMagicAndConst>());
    }
  }

  [Test]
  public async Task TestConditionalAndPointerMagicRoundTrip() {
    var expected = new ConditionalAndPointerMagic {
        Footer = 99,
        Target = new SubBlock { Value = 555 },
    };

    var bw = new SchemaBinaryWriter();
    expected.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var actual = br.ReadNew<ConditionalAndPointerMagic>();

    Assert.AreEqual(expected.Footer, actual.Footer);
    Assert.AreEqual(expected.Target.Value, actual.Target.Value);
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  [Magic("BE16", Encoding = TextEncoding.Utf16)]
  public partial class StaticUtf16BeMagic : IBinaryConvertible {
    [Magic("\u20AC\u00E9\u00FF", Encoding = TextEncoding.Windows1252)]
    public uint Value { get; set; }

    [Magic("U32", Encoding = TextEncoding.Utf32, NullTerminated = true)]
    public byte Tag { get; set; }
  }

  [Test]
  public async Task TestStaticEndianUnicodeAndWindows1252MagicRoundTrip() {
    // 8 ("BE16" UTF-16BE) + 3 (Windows1252 "€éÿ") + 4 (Value) + 16 ("U32\0" UTF-32BE) + 1 (Tag) = 32
    Assert.AreEqual(32, StaticUtf16BeMagic.SCHEMA_SIZE);
    var value = new StaticUtf16BeMagic {
        Value = 0x11223344,
        Tag = 0x55,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(value, Endianness.LittleEndian);
  }

  [BinarySchema]
  [Magic("NODE", ReverseBytes = true)]
  public partial class ReversedMagicSpanBlock : IBinaryConvertible {
    public uint Size { get; set; }
  }

  [Test]
  public async Task TestReversedMagicBytesRoundTripAndWireOrder() {
    var src = new ReversedMagicSpanBlock { Size = 42 };
    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        new byte[] { (byte) 'E', (byte) 'D', (byte) 'O', (byte) 'N', 0, 0, 0, 42 },
        bytes);

    await BinarySchemaAssert.WritesAndReadsIdentically(src, Endianness.BigEndian);

    // Verify Read fails when non-reversed "NODE" appears on wire.
    var wrong = new byte[] { (byte) 'N', (byte) 'O', (byte) 'D', (byte) 'E', 0, 0, 0, 42 };
    using var br = new SchemaBinaryReader(new MemoryStream(wrong), Endianness.BigEndian);
    Assert.Catch<System.Exception>(() => br.ReadNew<ReversedMagicSpanBlock>());
  }
}

