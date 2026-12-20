using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;

namespace schema.binary;

public partial class StringEncodingTests {
  [BinarySchema]
  public partial class Wrapper : IBinaryConvertible {
    [CharCount(10)]
    [StringEncoding(TextEncoding.ShiftJis)]
    public string Field { get; set; } = "";
  }

  [Test]
  public async Task TestShiftJisFixedCharCountRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new Wrapper { Field = "テスト123" });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new Wrapper { Field = "ASCII" });
  }
}