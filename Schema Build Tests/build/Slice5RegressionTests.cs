using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class Slice5RegressionTests {
  [BinarySchema]
  public partial class MultibyteStringsWrapper : IBinaryConvertible {
    [StringLengthSource(SchemaIntegerType.BYTE)]
    [StringEncoding(StringEncodingType.UTF8)]
    public string Utf8Immediate { get; set; }

    [StringLengthSource(12)]
    [StringEncoding(StringEncodingType.UTF16)]
    public string Utf16Fixed { get; set; }

    [WLengthOfString(nameof(DynamicUtf8))]
    private byte len_;

    [RStringLengthSource(nameof(len_))]
    [StringEncoding(StringEncodingType.UTF8)]
    public string DynamicUtf8 { get; set; }
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public async Task TestMultibyteStringsRoundTrip(Endianness endianness) {
    var input = new MultibyteStringsWrapper {
        Utf8Immediate = "你好世界!",
        Utf16Fixed = "Abc你",
        DynamicUtf8 = "テスト",
    };

    var bw = new SchemaBinaryWriter(endianness);
    input.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes), endianness);
    var output = br.ReadNew<MultibyteStringsWrapper>();

    Assert.AreEqual(input.Utf8Immediate, output.Utf8Immediate);
    Assert.AreEqual(input.Utf16Fixed, output.Utf16Fixed);
    Assert.AreEqual(input.DynamicUtf8, output.DynamicUtf8);
  }
}
