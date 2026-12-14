using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

namespace app.schema.model;

public partial class ShadowedNamespaceChunksTests {
  [BinarySchema]
  public partial class ShadowPayloadA : IBinaryConvertible {
    public int A { get; set; }
  }

  [BinarySchema]
  public partial class ShadowPayloadB : IBinaryConvertible {
    public short B { get; set; }
  }

  [BinarySchema]
  [Chunks]
  public partial class ShadowedNamespaceChunksDoc : IBinaryConvertible {
    [ChunkCase("PAYA")]
    public partial ShadowPayloadA? First { get; }

    [ChunkCase("PAYB")]
    public partial ShadowPayloadB? Second { get; }
  }

  [Test]
  public async Task TestNamespaceWithSchemaSegmentCompilesAndRoundTrips() {
    var doc = new ShadowedNamespaceChunksDoc();
    doc.AddChunk(new ShadowPayloadA { A = 11 });
    doc.AddChunk(new ShadowPayloadB { B = 22 });
    await BinarySchemaAssert.WritesAndReadsIdentically(doc);
  }
}

