using System;
using System.IO;

using NUnit.Framework;


namespace schema.util.streams;

public class ReadableStreamTests {
  [Test]
  public void TestPosition() {
    var ms = new MemoryStream([1, 2, 3]);
    var rs = new ReadableStream(ms);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, rs.Position);

    rs.Position = 2;
    Assert.AreEqual(2, ms.Position);
    Assert.AreEqual(2, rs.Position);
  }

  [Test]
  public void TestLength() {
    var ms = new MemoryStream([1, 2, 3]);
    var rs = new ReadableStream(ms);

    Assert.AreEqual(3, ms.Length);
    Assert.AreEqual(3, rs.Length);
  }

  [Test]
  public void TestReadByte() {
    var ms = new MemoryStream([1, 2, 3]);
    var rs = new ReadableStream(ms);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, rs.Position);

    Assert.AreEqual(1, rs.ReadByte());
    Assert.AreEqual(1, ms.Position);
    Assert.AreEqual(1, rs.Position);

    Assert.AreEqual(2, rs.ReadByte());
    Assert.AreEqual(2, ms.Position);
    Assert.AreEqual(2, rs.Position);
  }

  [Test]
  public void TestReadSpan() {
    var ms = new MemoryStream([1, 2, 3]);
    var rs = new ReadableStream(ms);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, rs.Position);

    Span<byte> span = stackalloc byte[5];

    Assert.AreEqual(3, rs.TryToReadIntoBuffer(span));
    Assert.AreEqual(3, ms.Position);
    Assert.AreEqual(3, rs.Position);

    CollectionAssert.AreEqual(new[] { 1, 2, 3, 0, 0 }, span.ToArray());
  }

  private sealed class ChunkedMemoryStream(byte[] data, int maxChunkSize)
      : MemoryStream(data) {
    public override int Read(byte[] buffer, int offset, int count)
      => base.Read(buffer, offset, Math.Min(count, maxChunkSize));

    public override int Read(Span<byte> buffer)
      => base.Read(buffer.Slice(0, Math.Min(buffer.Length, maxChunkSize)));
  }

  [Test]
  public void TestReadIntoBufferHandlesChunkedStream() {
    var expected = new byte[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
    using var chunked = new ChunkedMemoryStream(expected, 2);
    var rs = new ReadableStream(chunked);

    Span<byte> buffer = stackalloc byte[expected.Length];
    rs.ReadIntoBuffer(buffer);
    CollectionAssert.AreEqual(expected, buffer.ToArray());
  }
}