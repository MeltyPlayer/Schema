using System;
using System.Buffers;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

using NUnit.Framework;

namespace schema.binary;

internal sealed class DirectMemoryAndPeekTests {
  private sealed unsafe class NonArrayMemoryManager : MemoryManager<byte> {
    private readonly byte[] backing_;
    private readonly GCHandle handle_;

    public NonArrayMemoryManager(byte[] source) {
      this.backing_ = source;
      this.handle_ = GCHandle.Alloc(source, GCHandleType.Pinned);
    }

    public override Span<byte> GetSpan()
      => new((void*) this.handle_.AddrOfPinnedObject(), this.backing_.Length);

    public override MemoryHandle Pin(int elementIndex = 0)
      => new((void*) (this.handle_.AddrOfPinnedObject() + elementIndex));

    public override void Unpin() { }

    protected override void Dispose(bool disposing) {
      if (this.handle_.IsAllocated) {
        this.handle_.Free();
      }
    }
  }

  [Test]
  public void TestNonArrayReadOnlyMemoryScalarsStringsVarintsAndPeeks() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteInt32(123456);
    bw.WriteInt24(-12345);
    bw.WriteUInt24(0xABCDEF);
    bw.WriteULeb128(300);
    bw.WriteSLeb128(-300);
    bw.WriteVlq(16385);
    bw.WriteNullTerminatedString("hello_direct");
    bw.WriteLine("line_one");
    bw.WriteNullTerminatedString(TextEncoding.Utf16, "utf16_direct");
    bw.WriteSingle(3.5f);
    bw.WriteDouble(7.25);

    var raw = bw.ToArray();
    using var mgr = new NonArrayMemoryManager(raw);
    var mem = mgr.Memory;

    using var br = new SchemaBinaryReader(mem, Endianness.LittleEndian);
    Assert.That(br.PeekInt32(), Is.EqualTo(123456));
    Assert.That(br.TryPeekInt32(out var peeked32), Is.True);
    Assert.That(peeked32, Is.EqualTo(123456));
    Assert.That(br.ReadInt32(), Is.EqualTo(123456));

    Assert.That(br.PeekInt24(), Is.EqualTo(-12345));
    Assert.That(br.TryPeekInt24(out var p24) && p24 == -12345, Is.True);
    Assert.That(br.ReadInt24(), Is.EqualTo(-12345));

    Assert.That(br.PeekUInt24(), Is.EqualTo(0xABCDEFu));
    Assert.That(br.ReadUInt24(), Is.EqualTo(0xABCDEFu));

    Assert.That(br.ReadULeb128(), Is.EqualTo(300UL));
    Assert.That(br.ReadSLeb128(), Is.EqualTo(-300L));
    Assert.That(br.ReadVlq(), Is.EqualTo(16385UL));

    Assert.That(br.ReadNullTerminatedString(), Is.EqualTo("hello_direct"));
    Assert.That(br.ReadLine(), Is.EqualTo("line_one"));
    Assert.That(
        br.ReadNullTerminatedString(TextEncoding.Utf16),
        Is.EqualTo("utf16_direct"));

    Assert.That(br.PeekSingle(), Is.EqualTo(3.5f));
    Assert.That(br.ReadSingle(), Is.EqualTo(3.5f));
    Assert.That(br.PeekDouble(), Is.EqualTo(7.25));
    Assert.That(br.ReadDouble(), Is.EqualTo(7.25));
    Assert.That(br.Eof, Is.True);
  }

  [Test]
  public void TestPeekAndTryPeekAcrossWindowAndStreamBoundaries() {
    var payload = new byte[12000];
    for (var i = 0; i < payload.Length; ++i) {
      payload[i] = (byte) (i & 0xFF);
    }

    using var ms = new MemoryStream(payload, writable: false);
    using var br = new SchemaBinaryReader(ms, Endianness.BigEndian);

    // Advance near the 8192 window boundary and peek across it.
    br.Position = 8190;
    Span<byte> peekSmall = stackalloc byte[8];
    br.PeekBytes(peekSmall);
    CollectionAssert.AreEqual(payload.AsSpan(8190, 8).ToArray(), peekSmall.ToArray());
    Assert.That(br.Position, Is.EqualTo(8190));

    Assert.That(br.TryPeekUInt32(out var u32), Is.True);
    var expected32 =
        ((uint) payload[8190] << 24) |
        ((uint) payload[8191] << 16) |
        ((uint) payload[8192] << 8) |
        payload[8193];
    Assert.That(u32, Is.EqualTo(expected32));
    Assert.That(br.Position, Is.EqualTo(8190));

    // Large PeekBytes (> 8192) also leaves position untouched.
    br.Position = 10;
    var largeBuf = new byte[9000];
    Assert.That(br.TryPeekBytes(largeBuf), Is.True);
    CollectionAssert.AreEqual(payload.AsSpan(10, 9000).ToArray(), largeBuf);
    Assert.That(br.Position, Is.EqualTo(10));

    // EOF boundary TryPeek returns false cleanly.
    br.Position = payload.Length - 2;
    Assert.That(br.TryPeekInt32(out _), Is.False);
    Assert.That(br.TryPeekInt16(out _), Is.True);
  }

  [Test]
  public void TestTryReadFixedSpanAndTransformPastEofDoNotUnderflow() {
    using var br = new SchemaBinaryReader(new byte[] { 1, 2, 3, 4 }, Endianness.LittleEndian);
    br.Position = 8; // Past EOF
    Assert.That(br.TryReadFixedSpan(4, out _), Is.False);
    Assert.That(br.TryReadFixedSpan(0, out _), Is.False);

    var called = false;
    br.BeginTransformRead((src, dst) => {
      called = true;
      Assert.That(src.Length, Is.EqualTo(0));
      dst.Write(new byte[] { 0x42 });
    });
    try {
      Assert.That(called, Is.True);
      Assert.That(br.ReadByte(), Is.EqualTo(0x42));
    } finally {
      br.EndTransformRead();
    }
    br.Close();
  }
}

