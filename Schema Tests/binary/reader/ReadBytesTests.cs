using System;
using System.IO;

using NUnit.Framework;


namespace schema.binary;

internal class ReadBytesTests {
  private sealed class ChunkedMemoryStream(byte[] data, int maxChunkSize)
      : MemoryStream(data) {
    public override int Read(byte[] buffer, int offset, int count)
      => base.Read(buffer, offset, Math.Min(count, maxChunkSize));

    public override int Read(Span<byte> buffer)
      => base.Read(buffer.Slice(0, Math.Min(buffer.Length, maxChunkSize)));
  }

  [Test]
  public void TestReadBytesUsesReadExactlyOnChunkedStream() {
    var expected = new byte[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
    using var chunked = new ChunkedMemoryStream(expected, 2);
    using var br = new SchemaBinaryReader(chunked);

    var actual = br.ReadBytes(expected.Length);
    CollectionAssert.AreEqual(expected, actual);
  }
}

