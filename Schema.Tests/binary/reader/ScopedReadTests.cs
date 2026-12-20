using System;
using System.IO;
using System.IO.Compression;
using System.Text;

using NUnit.Framework;

using schema.util.asserts;

namespace schema.binary;

internal class ScopedReadTests {
  [Test]
  public void TestScopedReadWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.ScopedRead(
        50,
        () => {
          Assert.AreEqual(3, br.Position);
          Assert.AreEqual(53, br.Length);

          br.Position = 4;
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(53, br.Length);
        });

    Assert.AreEqual(53, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    var returnValue = br.ScopedRead(
        50,
        () => {
          Assert.AreEqual(3, br.Position);
          Assert.AreEqual(53, br.Length);

          br.Position = 4;
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(53, br.Length);

          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(53, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithoutLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.ScopedReadAt(
        4,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(100, br.Length);
        });

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.ScopedReadAt(
        4,
        50,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(54, br.Length);
        });

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithoutLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    var returnValue = br.ScopedReadAt(
        4,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(100, br.Length);
          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    var returnValue = br.ScopedReadAt(
        4,
        50,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(54, br.Length);
          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestReadBytesEnforcesScopedReadBounds() {
    var data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    br.ScopedReadAt(1, 3, () => {
      Span<byte> ok = stackalloc byte[3];
      br.ReadBytes(ok);
      CollectionAssert.AreEqual(new byte[] { 2, 3, 4 }, ok.ToArray());

      Assert.Throws<Asserts.AssertionException>(() => {
        Span<byte> pastEnd = stackalloc byte[1];
        br.ReadBytes(pastEnd);
      });
    });

    br.ScopedReadAt(2, 2, () => {
      Assert.Throws<Asserts.AssertionException>(() => {
        Span<byte> tooBig = stackalloc byte[4];
        br.ReadBytes(tooBig);
      });
    });
  }

  [Test]
  public void TestReadCharsEncodingEnforcesScopedReadBoundsAndDoesNotReadGarbage() {
    var data = Encoding.UTF8.GetBytes("abcdefgh");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    br.ScopedReadAt(1, 3, () => {
      var chars = br.ReadChars(Encoding.UTF8, 2);
      CollectionAssert.AreEqual(new[] { 'b', 'c' }, chars);

      Assert.Throws<Asserts.AssertionException>(() => {
        br.ReadChars(Encoding.UTF8, 2);
      });
    });
  }

  [Test]
  public void TestScopedReadAtEnforcesPrimitiveBoundsAndRestoresOnException() {
    var data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
    using var br = new SchemaBinaryReader(new MemoryStream(data), Endianness.LittleEndian);

    br.Position = 1;
    Assert.Throws<Asserts.AssertionException>(() => {
      br.ScopedReadAt(2, 2, () => {
        br.ReadInt32(); // tries to read 4 bytes in a 2-byte scope
      });
    });

    Assert.AreEqual(1, br.Position);
    Assert.AreEqual(8, br.Length);

    br.Position = 5;
    br.PushBasePositionScope();
    br.ScopedReadAt(-3, 2, () => {
      Assert.AreEqual(-3, br.Position);
      Assert.AreEqual(-1, br.Length);
      Assert.AreEqual(0x0403, br.ReadUInt16());
    });
    br.PopBasePositionScope();
  }

  [Test]
  public void TestScopedReadTransformedStreamPreservesEndiannessAndProvided() {
    byte[] payload;
    using (var compressed = new MemoryStream()) {
      using (var ds = new DeflateStream(compressed, CompressionMode.Compress, leaveOpen: true)) {
        // Big-endian: int32 = 0x12345678, followed by uint16 = 0xBEEF
        ds.Write([0x12, 0x34, 0x56, 0x78, 0xBE, 0xEF]);
      }
      payload = compressed.ToArray();
    }

    var outer = new byte[4 + payload.Length + 2];
    outer[0] = 0xAA;
    Array.Copy(payload, 0, outer, 4, payload.Length);
    outer[4 + payload.Length] = 0x99;

    using var br = new SchemaBinaryReader(outer.AsMemory(), Endianness.BigEndian);
    br.AssertByte(0xAA);
    br.Position = 4;
    br.PushProvided("context-ok");

    using var compressedSlice = new MemoryStream(outer, 4, payload.Length);
    using var deflate = new DeflateStream(compressedSlice, CompressionMode.Decompress);

    var result = br.ScopedRead(
        deflate,
        () => {
          Assert.AreEqual(Endianness.BigEndian, br.Endianness);
          Assert.AreEqual("context-ok", br.GetProvided<string>());
          var v1 = br.ReadInt32();
          var v2 = br.ReadUInt16();
          Assert.IsTrue(br.Eof);
          return (v1, v2);
        });

    Assert.AreEqual((0x12345678, (ushort) 0xBEEF), result);
    Assert.AreEqual(4, br.Position);
    Assert.AreEqual(outer.Length, br.Length);
    br.Position = 4 + payload.Length;
    Assert.AreEqual(0x99, br.ReadByte());
    br.PopProvided();
  }

  [Test]
  public void TestLeaveOpenAndTryReadPeekAndTryPeek() {
    var ms = new MemoryStream([0x11, 0x22, 0x33, 0x44, 0x55]);
    using (var br = new SchemaBinaryReader(ms, Endianness.BigEndian, leaveOpen: true)) {
      Assert.AreEqual(0x1122, br.PeekUInt16());
      Assert.AreEqual(0, br.Position);

      Assert.IsTrue(br.TryPeekInt32(out var i32));
      Assert.AreEqual(0x11223344, i32);
      Assert.AreEqual(0, br.Position);

      Assert.IsTrue(br.TryReadUInt16(out var u16));
      Assert.AreEqual(0x1122, u16);
      Assert.AreEqual(2, br.Position);

      Assert.IsFalse(br.TryPeekInt32(out _));
      Assert.IsFalse(br.TryReadInt32(out _));
      Assert.AreEqual(2, br.Position);

      Span<byte> peekBuf = stackalloc byte[3];
      Assert.IsTrue(br.TryPeekBytes(peekBuf));
      CollectionAssert.AreEqual(new byte[] { 0x33, 0x44, 0x55 }, peekBuf.ToArray());
      Assert.AreEqual(2, br.Position);
      Assert.IsTrue(br.TryReadBytes(peekBuf));
      Assert.AreEqual(5, br.Position);
      Assert.IsFalse(br.TryReadByte(out _));
    }

    // Stream remains open and synced to reader cursor because leaveOpen: true
    Assert.IsTrue(ms.CanRead);
    Assert.AreEqual(5, ms.Position);
    ms.Dispose();
  }

  private sealed class TagBox {
    public int Tag { get; init; }
  }

  [Test]
  public void TestScopedReadTransformedStreamIsolatesSharedAndClampsNestedAndRestoresOnEx() {
    using var ms = new MemoryStream(new byte[] { 1, 2, 3, 4, 5, 6 });
    using var br = new SchemaBinaryReader(ms, Endianness.LittleEndian);

    // Outer stream has a shared object cached at offset 0.
    Assert.IsFalse(br.TryGetShared<TagBox>(0, out var outerBox));
    Assert.IsNull(outerBox);
    br.SetShared(0, new TagBox { Tag = 111 });

    // Transformed stream at offset 0 must not see the outer shared object.
    using var innerStream = new MemoryStream(new byte[] { 7, 8, 9, 10 });
    br.ScopedRead(innerStream, () => {
      Assert.IsFalse(br.TryGetShared<TagBox>(0, out var innerBox));
      Assert.IsNull(innerBox);
      br.SetShared(0, new TagBox { Tag = 222 });
    });

    Assert.IsTrue(br.TryGetShared<TagBox>(0, out var restoredOuter));
    Assert.AreEqual(111, restoredOuter!.Tag);

    // Nested ScopedReadAt clamps to parent scope length.
    br.ScopedReadAt(1, 3, () => {
      br.ScopedReadAt(2, 50, () => {
        Assert.AreEqual(2, br.Position);
        Assert.AreEqual(4, br.Length);
      });
    });

    // ScopedReadInt32At restores position on EOF exception.
    br.Position = 1;
    Assert.Throws<Asserts.AssertionException>(() => br.ScopedReadInt32At(5));
    Assert.AreEqual(1, br.Position);
  }

  private sealed class NativeArrayMemoryManager(byte[] data)
      : System.Buffers.MemoryManager<byte> {
    public override Span<byte> GetSpan() => data;
    public override System.Buffers.MemoryHandle Pin(int elementIndex = 0)
      => throw new NotSupportedException();
    public override void Unpin() { }
    protected override void Dispose(bool disposing) { }
  }

  private sealed class NonMemorySeekableStream(byte[] data)
      : schema.util.streams.ReadableStream(new MemoryStream(data), false);

  [Test]
  public void TestReadAheadWindowBoundariesMemoryManagerAndEnterScopedRead() {
    var payload = new byte[20_000];
    for (var i = 0; i < payload.Length; i += 4) {
      BitConverter.TryWriteBytes(payload.AsSpan(i, 4), i);
    }

    // Stream read-ahead path across 8 KB boundaries + in-window/out-of-window seeks.
    using (var br = new SchemaBinaryReader(
        (schema.util.streams.ISeekableReadableStream) new NonMemorySeekableStream(payload),
        Endianness.LittleEndian)) {
      Assert.AreEqual(0, br.ReadInt32());
      br.Position = 8190; // straddles 8192 boundary
      Assert.AreEqual(BitConverter.ToInt32(payload, 8190), br.ReadInt32());
      br.Position = 8192; // backward seek inside current window
      Assert.AreEqual(8192, br.ReadInt32());
      br.Position = 19_000; // forward out-of-window seek
      Assert.AreEqual(19_000, br.ReadInt32());
      br.Position = 4; // backward out-of-window seek
      Assert.AreEqual(4, br.ReadInt32());

      using (br.EnterScopedRead(12)) {
        Assert.AreEqual(8, br.Position);
        Assert.AreEqual(20, br.Length);
        Assert.AreEqual(8, br.ReadInt32());
      }
      Assert.AreEqual(20, br.Position);
      Assert.AreEqual(payload.Length, br.Length);
    }

    // MemoryManager (non-array ReadOnlyMemory<byte>) path + EnterScopedRead.
    using (var memMgr = new NativeArrayMemoryManager([10, 0, 0, 0, 20, 0, 0, 0])) {
      using var br = new SchemaBinaryReader(memMgr.Memory, Endianness.LittleEndian);
      Assert.AreEqual(10, br.ReadInt32());
      Assert.AreEqual(20, br.ReadInt32());
    }

    // Non-zero MemoryStream initial position + ArraySegment non-zero offset.
    using (var ms = new MemoryStream(payload, 12, 32)) {
      ms.Position = 8;
      using var br = new SchemaBinaryReader(ms, Endianness.LittleEndian);
      Assert.AreEqual(8, br.Position);
      Assert.AreEqual(20, br.ReadInt32());
    }
  }

  private sealed class NonSeekableMemoryStream(byte[] data) : Stream {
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
  public void TestUnboundedNonSeekableEdgeCases() {
    // 1. AssertNotEof throws EndOfStreamException (not NotSupportedException).
    using (var eofBr = new SchemaBinaryReader(new NonSeekableMemoryStream([0x01]))) {
      Assert.AreEqual(0x01, eofBr.ReadByte());
      Assert.Throws<EndOfStreamException>(() => eofBr.AssertNotEof());
      Assert.IsEmpty(eofBr.ReadToEnd());
    }

    // 2. PeekUNorm8 / PeekSNorm8 at read-ahead window boundary (8192).
    var boundaryData = new byte[9000];
    boundaryData[8192] = 0xFF;
    boundaryData[8193] = 0x7F;
    using (var peekBr = new SchemaBinaryReader(new NonSeekableMemoryStream(boundaryData))) {
      peekBr.ReadBytes(8192);
      Assert.AreEqual(1.0f, peekBr.PeekUNorm8(), 0.0001f);
      Assert.AreEqual(0xFF, peekBr.ReadByte());
      Assert.AreEqual(1.0f, peekBr.PeekSNorm8(), 0.0001f);
      Assert.AreEqual(0x7F, peekBr.ReadByte());
    }

    // 3. Large ScopedRead (> 8192 bytes) and ReadToEnd / ReadUpTo without backwards seek.
    var scopedData = new byte[10_005];
    scopedData[0] = 0x42;
    scopedData[9999] = 0x24;
    scopedData[10_000] = (byte) 'o';
    scopedData[10_001] = (byte) 'k';
    scopedData[10_002] = (byte) ';';
    scopedData[10_003] = 0x77;
    scopedData[10_004] = 0x88;
    using (var br = new SchemaBinaryReader(new NonSeekableMemoryStream(scopedData))) {
      br.ScopedRead(10_000, () => {
        Assert.AreEqual(0x42, br.ReadByte());
        var innerRest = br.ReadBytes(9998);
        Assert.AreEqual(9998, innerRest.Length);
        Assert.AreEqual(0x24, br.ReadByte());
      });
      Assert.AreEqual("ok", br.ReadUpTo(';'));
      CollectionAssert.AreEqual(new byte[] { 0x77, 0x88 }, br.ReadToEnd());
    }
  }

  [Test]
  public void TestSlice4MemoryStreamDisposeAndNonSeekableAndTransformFixes() {
    // 1. Exportable MemoryStream with leaveOpen: false MUST dispose the MemoryStream
    var ownedMs = new MemoryStream([1, 2, 3, 4]);
    using (var ownedBr = new SchemaBinaryReader(ownedMs, leaveOpen: false)) {
      Assert.AreEqual(1, ownedBr.ReadByte());
    }
    Assert.IsFalse(ownedMs.CanRead);
    Assert.Throws<ObjectDisposedException>(() => _ = ownedMs.Length);

    // 2. BeginScopedRead(len) and ScopedReadGuard clamp len to parent scope
    using (var br = new SchemaBinaryReader([1, 2, 3, 4, 5])) {
      br.Position = 2;
      var clampedEnd = br.BeginScopedRead(100);
      Assert.AreEqual(5, clampedEnd);
      Assert.AreEqual(5, br.Length);
      Assert.AreEqual(3, br.Length - br.Position);
      br.EndScopedRead();

      br.Position = 1;
      using (var guard = br.EnterScopedRead(100)) {
        Assert.AreEqual(5, br.Length);
        Assert.AreEqual(4, br.Length - br.Position);
      }
      Assert.AreEqual(5, br.Position);
    }

    // 3. TransformReadFrame isolates endianness mutations inside transform scope
    using (var br = new SchemaBinaryReader([0x12, 0x34, 0x56, 0x78], Endianness.BigEndian)) {
      br.ScopedRead(2, () => {
        br.ScopedRead(
            static (src, dst) => {
              var s = dst.GetSpan(src.Length);
              src.CopyTo(s);
              dst.Advance(src.Length);
            },
            () => {
              br.PushContainerEndianness(Endianness.LittleEndian);
              Assert.AreEqual(Endianness.LittleEndian, br.Endianness);
              Assert.AreEqual(0x3412, br.ReadUInt16());
            });
      });
      Assert.AreEqual(Endianness.BigEndian, br.Endianness);
      Assert.AreEqual(0x5678, br.ReadUInt16());
    }

    // 4. Non-seekable forward skip hitting EOF records actual bytes skipped, not targetAbsolute
    using (var br = new SchemaBinaryReader(new NonSeekableMemoryStream([1, 2, 3]))) {
      Assert.Throws<EndOfStreamException>(() => br.Position = 10);
      Assert.AreEqual(3, br.Position);
    }

    // 5. Non-seekable >4KB TryPeekBytes, ReadUpTo across chunk boundaries, ReadChars(UTF8), and trailing ReadUnmanagedStructsUntilEof
    var largeNonSeek = new byte[5000];
    for (var i = 0; i < largeNonSeek.Length; ++i) {
      largeNonSeek[i] = (byte) (i & 0xFF);
    }
    using (var br = new SchemaBinaryReader(new NonSeekableMemoryStream(largeNonSeek))) {
      var peek5000 = new byte[5000];
      Assert.IsTrue(br.TryPeekBytes(peek5000));
      CollectionAssert.AreEqual(largeNonSeek, peek5000);
      Assert.AreEqual(0, br.Position);
    }

    // ReadUpTo(string[]) partial match across 4096 read-ahead boundary on non-seekable stream
    var textBuf = new byte[4110];
    Array.Fill(textBuf, (byte) 'a');
    textBuf[4095] = (byte) '\r';
    textBuf[4096] = (byte) 'x'; // partial match of "\r\n" crossing boundary!
    textBuf[4097] = (byte) 'E';
    textBuf[4098] = (byte) 'N';
    textBuf[4099] = (byte) 'D';
    textBuf[4100] = (byte) 'z';
    using (var br = new SchemaBinaryReader(new NonSeekableMemoryStream(textBuf))) {
      br.ReadBytes(4090);
      var line = br.ReadUpTo(["\r\n", "END"]);
      Assert.AreEqual("aaaaa\rx", line);
      Assert.AreEqual((byte) 'z', br.ReadByte());
    }

    // Non-seekable ReadChars(UTF8) near boundary & ReadUnmanagedStructsUntilEof with trailing partial bytes
    var utf8NonSeek = Encoding.UTF8.GetBytes("héllo_utf8");
    using (var br = new SchemaBinaryReader(new NonSeekableMemoryStream(utf8NonSeek))) {
      var chars = br.ReadChars(Encoding.UTF8, 5);
      Assert.AreEqual("héllo", new string(chars));
    }

    byte[] structWithTail = [1, 0, 0, 0, 2, 0, 0, 0, 0xAA, 0xBB, 0xCC];
    using (var br = new SchemaBinaryReader(new NonSeekableMemoryStream(structWithTail), Endianness.LittleEndian)) {
      var ints = br.ReadUnmanagedStructsUntilEof<int>(0);
      CollectionAssert.AreEqual(new[] { 1, 2 }, ints);
    }
  }
}