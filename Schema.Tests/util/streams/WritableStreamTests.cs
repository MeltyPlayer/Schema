using System;
using System.IO;
using System.Linq;

using NUnit.Framework;


namespace schema.util.streams;

public class WritableStreamTests {
  [Test]
  public void TestPosition() {
    var ms = new MemoryStream([1, 2, 3]);
    var ws = new WritableStream(ms);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, ws.Position);

    ws.Position = 2;
    Assert.AreEqual(2, ms.Position);
    Assert.AreEqual(2, ws.Position);
  }

  [Test]
  public void TestLength() {
    var ms = new MemoryStream([1, 2, 3]);
    var ws = new WritableStream(ms);

    Assert.AreEqual(3, ms.Length);
    Assert.AreEqual(3, ws.Length);
  }

  [Test]
  public void TestWriteByte() {
    var data = new byte[] { 1, 2, 3 };
    var ms = new MemoryStream(data);
    var ws = new WritableStream(ms);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, ws.Position);

    ws.WriteByte(5);
    Assert.AreEqual(5, data[0]);
    Assert.AreEqual(1, ms.Position);
    Assert.AreEqual(1, ws.Position);

    ws.WriteByte(6);
    Assert.AreEqual(6, data[1]);
    Assert.AreEqual(2, ms.Position);
    Assert.AreEqual(2, ws.Position);
  }

  [Test]
  public void TestWriteSpan() {
    var ms = new MemoryStream();
    var ws = new WritableStream(ms);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, ws.Position);

    ReadOnlySpan<byte> span = [5, 6, 7, 8, 9];

    ws.Write(span);
    Assert.AreEqual(5, ms.Position);
    Assert.AreEqual(5, ws.Position);

    CollectionAssert.AreEqual(new[] { 5, 6, 7, 8, 9 }, ms.ToArray());
  }

  [Test]
  public void TestWriteReadableStream() {
    var ms = new MemoryStream();
    var ws = new WritableStream(ms);
    var rs = new ReadableStream([5, 6, 7, 8, 9]);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, ws.Position);
    Assert.AreEqual(0, rs.Position);

    ws.Write(rs);
    Assert.AreEqual(rs.Length, ms.Position);
    Assert.AreEqual(rs.Length, ws.Position);
    Assert.AreEqual(rs.Length, rs.Position);

    CollectionAssert.AreEqual(new[] { 5, 6, 7, 8, 9 }, ms.ToArray());
  }

  [Test]
  public void TestWriteLongReadableStream() {
    var readData =
        Enumerable.Range(0, 300_000).Select(i => (byte) i).ToArray();

    var ms = new MemoryStream();
    var ws = new WritableStream(ms);
    var rs = new ReadableStream(readData);

    Assert.AreEqual(0, ms.Position);
    Assert.AreEqual(0, ws.Position);
    Assert.AreEqual(0, rs.Position);

    ws.Write(rs);
    Assert.AreEqual(readData.Length, ms.Position);
    Assert.AreEqual(readData.Length, ws.Position);
    Assert.AreEqual(readData.Length, rs.Position);

    CollectionAssert.AreEqual(readData, ms.ToArray());
  }

  [Test]
  public void TestWritableStreamGuardsAndLeaveOpen() {
    Assert.Throws<ArgumentNullException>(() => _ = new WritableStream(null!));
    using var readOnly = new MemoryStream([1, 2], writable: false);
    Assert.Throws<ArgumentException>(() => _ = new WritableStream(readOnly));

    using var ms = new MemoryStream();
    using (var ws = new WritableStream(ms, leaveOpen: true)) {
      ws.WriteByte(0xAB);
    }
    Assert.IsTrue(ms.CanWrite);
    Assert.AreEqual(1, ms.Length);
  }

  [Test]
  public void TestNonSeekableWritableStreamThrows() {
    using var nonSeekable = new NonSeekableWritableStream();
    Assert.Throws<ArgumentException>(() => _ = new WritableStream(nonSeekable));
  }

  private sealed class NonSeekableWritableStream : Stream {
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position {
      get => throw new NotSupportedException();
      set => throw new NotSupportedException();
    }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) { }
  }
}