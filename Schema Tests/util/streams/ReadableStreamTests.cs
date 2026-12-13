using System;
using System.IO;
using System.Text;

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

  [Test]
  public void TestReadableStreamGuardsAndEndOfStreamOnReadByte() {
    Assert.Throws<ArgumentNullException>(() => _ = new ReadableStream((Stream) null!));

    var unseekable = new NonSeekableReadStream();
    Assert.Throws<ArgumentException>(() => _ = new ReadableStream(unseekable));

    var rs = new ReadableStream(new MemoryStream());
    Assert.Throws<EndOfStreamException>(() => rs.ReadByte());
    Assert.AreEqual(0, rs.ReadAllBytes().Length);
  }

  private sealed class NonSeekableReadStream : Stream {
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => 0; set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => 0;
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
  }

  [Test]
  public void TestUnbufferedStreamReaderBomsAndSurrogatePairs() {
    // FromString uses UTF-16 BOM
    using (var fromStr = StreamReaderUtil.FromString("ab😀c")) {
      Assert.False(fromStr.Eof);
      Assert.Greater(fromStr.MaxRemainingChars, 0);
      Assert.AreEqual('a', fromStr.ReadChar());
      Span<char> buf = stackalloc char[4];
      var read = fromStr.ReadChars(buf);
      Assert.AreEqual(4, read);
      Assert.AreEqual("b😀c", new string(buf));
      Assert.True(fromStr.Eof);
      Assert.False(fromStr.TryReadChar(out _));
    }

    // Exercise UTF-8, UTF-16BE, UTF-32LE, and UTF-32BE BOM detection + surrogate split across ReadChars(1)
    byte[][] boms = [
        [0xEF, 0xBB, 0xBF, (byte) 'h', (byte) 'i'],
        [0xFE, 0xFF, 0x00, (byte) 'h', 0x00, (byte) 'i'],
        [0xFF, 0xFE, 0x00, 0x00, (byte) 'h', 0, 0, 0, (byte) 'i', 0, 0, 0],
        [0x00, 0x00, 0xFE, 0xFF, 0, 0, 0, (byte) 'h', 0, 0, 0, (byte) 'i'],
    ];
    foreach (var data in boms) {
      using var reader = new UnbufferedStreamReader(new MemoryStream(data), Encoding.UTF8);
      Assert.AreEqual('h', reader.ReadChar());
      Assert.AreEqual('i', reader.ReadChar());
      reader.Position = 0;
      Assert.AreEqual('h', reader.ReadChar());
    }
  }
}