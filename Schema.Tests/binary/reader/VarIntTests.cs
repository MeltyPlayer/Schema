using System;
using System.IO;

using NUnit.Framework;


namespace schema.binary.reader;

internal class VarIntTests {
  [Test]
  public void TestZigZag32EncodingAndRoundTrip() {
    int[] values = [0, -1, 1, -2, 2, -64, 63, -65, 64, -8192, 8191, int.MinValue, int.MaxValue];

    var bw = new SchemaBinaryWriter();
    bw.WriteZigZag32s(values);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    // Spot-check canonical zigzag varint wire encoding for 0 -> 0x00, -1 -> 0x01, 1 -> 0x02, -2 -> 0x03.
    Assert.AreEqual(0x00, bytes[0]);
    Assert.AreEqual(0x01, bytes[1]);
    Assert.AreEqual(0x02, bytes[2]);
    Assert.AreEqual(0x03, bytes[3]);

    using var br = new SchemaBinaryReader(bytes);
    foreach (var expected in values) {
      Assert.IsTrue(br.TryPeekZigZag32(out var peeked));
      Assert.AreEqual(expected, peeked);
      Assert.AreEqual(expected, br.PeekZigZag32());
      br.AssertZigZag32(expected);
    }

    Assert.IsFalse(br.TryPeekZigZag32(out _));
    Assert.IsFalse(br.TryReadZigZag32(out _));

    br.Position = 0;
    CollectionAssert.AreEqual(values, br.ReadZigZag32s(values.Length));
  }

  [Test]
  public void TestZigZag64EncodingAndRoundTrip() {
    long[] values = [0, -1, 1, -2, 2, int.MinValue, int.MaxValue, -1000000000000L, 1000000000000L, long.MinValue, long.MaxValue];

    var bw = new SchemaBinaryWriter();
    bw.WriteZigZag64s(values);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    using var br = new SchemaBinaryReader(bytes);
    foreach (var expected in values) {
      Assert.IsTrue(br.TryPeekZigZag64(out var peeked));
      Assert.AreEqual(expected, peeked);
      Assert.AreEqual(expected, br.PeekZigZag64());
      br.AssertZigZag64(expected);
    }

    Assert.IsFalse(br.TryPeekZigZag64(out _));
    Assert.IsFalse(br.TryReadZigZag64(out _));

    br.Position = 0;
    CollectionAssert.AreEqual(values, br.ReadZigZag64s(values.Length));
  }

  private sealed class NonSeekableStream(byte[] data) : Stream {
    private int offset_;
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position {
      get => throw new NotSupportedException();
      set => throw new NotSupportedException();
    }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin)
      => throw new NotSupportedException();
    public override void SetLength(long value)
      => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count)
      => throw new NotSupportedException();
    public override int Read(byte[] buffer, int offset, int count) {
      var toCopy = Math.Min(count, data.Length - this.offset_);
      if (toCopy <= 0) {
        return 0;
      }
      Buffer.BlockCopy(data, this.offset_, buffer, offset, toCopy);
      this.offset_ += toCopy;
      return toCopy;
    }
  }

  [Test]
  public void TestZigZag32ThrowsOn33BitOverflow() {
    // 6-byte LEB128 > uint.MaxValue
    byte[] tooBig = [0x80, 0x80, 0x80, 0x80, 0x10];
    using var br = new SchemaBinaryReader(tooBig);
    Assert.Throws<OverflowException>(() => br.ReadZigZag32());
    br.Position = 0;
    Assert.IsFalse(br.TryReadZigZag32(out _));
    Assert.AreEqual(0, br.Position);

    // 10th-byte overflow checks for ULeb128 and SLeb128
    byte[] u64Overflow = [0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x02];
    using var u64Br = new SchemaBinaryReader(u64Overflow);
    Assert.IsFalse(u64Br.TryReadULeb128(out _));
    Assert.AreEqual(0, u64Br.Position);

    byte[] s64Overflow = [0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x7E];
    using var s64Br = new SchemaBinaryReader(s64Overflow);
    Assert.IsFalse(s64Br.TryReadSLeb128(out _));
    Assert.AreEqual(0, s64Br.Position);

    // Non-seekable truncated varint rollback returns false without throwing NotSupportedException
    byte[] trunc = [0x80, 0x80];
    using var nsU = new SchemaBinaryReader(new NonSeekableStream(trunc));
    Assert.IsFalse(nsU.TryReadULeb128(out _));
    Assert.AreEqual(0, nsU.Position);

    using var nsS = new SchemaBinaryReader(new NonSeekableStream(trunc));
    Assert.IsFalse(nsS.TryReadSLeb128(out _));
    Assert.AreEqual(0, nsS.Position);

    using var nsV = new SchemaBinaryReader(new NonSeekableStream(trunc));
    Assert.IsFalse(nsV.TryReadVlq(out _));
    Assert.AreEqual(0, nsV.Position);
  }
}

