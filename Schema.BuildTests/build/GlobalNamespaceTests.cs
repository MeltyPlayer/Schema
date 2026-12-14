using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.testing;


[BinarySchema]
public partial class GlobalNamespaceSchema : IBinaryConvertible {
  public int Value { get; set; }
}

namespace build {
  internal class GlobalNamespaceTests {
    [Test]
    public async Task TestGlobalNamespaceSchemaRoundTrips() {
      var expected = new GlobalNamespaceSchema { Value = 12345 };
      await BinarySchemaAssert.WritesAndReadsIdentically(expected);
    }
  }
}

