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
}