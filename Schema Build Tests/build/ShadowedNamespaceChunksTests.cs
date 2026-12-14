using System.Collections.Generic;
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

  [BinarySchema]
  [Chunks(SizeType = IntegerType.UInt32)]
  public partial class ShadowedNamespaceChunksWithDefaultDoc
      : IBinaryConvertible {
    [ChunkCase("PAYA")]
    public partial ShadowPayloadA? First { get; }

    [ChunkDefault]
    public partial IReadOnlyList<ChunkEntry<string, byte[]>> Unknowns { get; }
  }

  [Test]
  public async Task TestNamespaceWithSchemaSegmentCompilesAndRoundTrips() {
    var doc = new ShadowedNamespaceChunksDoc();
    doc.AddChunk(new ShadowPayloadA { A = 11 });
    doc.AddChunk(new ShadowPayloadB { B = 22 });
    await BinarySchemaAssert.WritesAndReadsIdentically(doc);
  }

  [Test]
  public async Task TestNamespaceWithSchemaSegmentAndChunkDefaultCompilesAndRoundTrips() {
    var doc = new ShadowedNamespaceChunksWithDefaultDoc();
    doc.AddChunk(new ShadowPayloadA { A = 11 });
    doc.AddUnknowns("UNKN", [1, 2, 3, 4]);
    await BinarySchemaAssert.WritesAndReadsIdentically(doc);
  }
}

