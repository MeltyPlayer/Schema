using System;
using System.Buffers;
using System.IO;
using System.Runtime.InteropServices;

using NUnit.Framework;

namespace schema.binary;

internal sealed class SimdAndReverseEndianParityTests {
  private sealed unsafe class PinnedMgr : MemoryManager<byte> {
    private readonly GCHandle handle_;
    private readonly int length_;

    public PinnedMgr(byte[] src) {
      this.length_ = src.Length;
      this.handle_ = GCHandle.Alloc(src, GCHandleType.Pinned);
    }

    public override Span<byte> GetSpan()
      => new((void*) this.handle_.AddrOfPinnedObject(), this.length_);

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
  public void TestUNorm8AndSNorm8BitExactAll256Values() {
    var bytes = new byte[256];
    for (var i = 0; i < 256; ++i) {
      bytes[i] = (byte) i;
    }

    using var brU = new SchemaBinaryReader(bytes);
    var actualU = brU.ReadUNorm8s(256);
    for (var i = 0; i < 256; ++i) {
      var expected = i / 255f;
      Assert.That(
          BitConverter.SingleToInt32Bits(actualU[i]),
          Is.EqualTo(BitConverter.SingleToInt32Bits(expected)),
          $"UNorm8 mismatch at {i}");
    }

    using var brS = new SchemaBinaryReader(bytes);
    var actualS = brS.ReadSNorm8s(256);
    for (var i = 0; i < 256; ++i) {
      var expected = Math.Max((sbyte) (byte) i / 127f, -1f);
      Assert.That(
          BitConverter.SingleToInt32Bits(actualS[i]),
          Is.EqualTo(BitConverter.SingleToInt32Bits(expected)),
          $"SNorm8 mismatch at {i}");
    }
  }

  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public void TestHalvesSNorm16UNorm16AcrossLengthsAndUnalignedOffsets(
      Endianness endianness) {
    short[] s16Samples = [
        short.MinValue, -32767, -16384, -1, 0, 1, 2, 16384, 32766, short.MaxValue,
        -12345, 12345, -7, 7, -100, 100, 200, -200, 300, -300, 400, -400, 500, -500, 600
    ];
    ushort[] halfBits = [
        0x0000, 0x8000, 0x3C00, 0xBC00, 0x7BFF, 0xFBFF, 0x0400, 0x0001,
        0x7C00, 0xFC00, 0x7E00, 0x3555, 0x4000, 0xC000, 0x4200, 0x4400,
        0x4500, 0x4600, 0x4700, 0x4800, 0x4900, 0x4A00, 0x4B00, 0x4C00, 0x4D00
    ];

    for (var len = 0; len <= s16Samples.Length; ++len) {
      using var bw = new SchemaBinaryWriter(endianness);
      bw.WriteByte(0xEE); // Force odd offset (+1)
      for (var i = 0; i < len; ++i) {
        bw.WriteInt16(s16Samples[i]);
      }
      for (var i = 0; i < len; ++i) {
        bw.WriteUInt16((ushort) s16Samples[i]);
      }
      for (var i = 0; i < len; ++i) {
        bw.WriteUInt16(halfBits[i]);
      }

      var raw = bw.ToArray();
      using var brArr = new SchemaBinaryReader(raw, endianness);
      brArr.AssertByte(0xEE);
      var sn = brArr.ReadSNorm16s(len);
      var un = brArr.ReadUNorm16s(len);
      var hv = brArr.ReadHalves(len);

      using var ms = new MemoryStream(raw);
      using var brStream = new SchemaBinaryReader(ms, endianness);
      brStream.AssertByte(0xEE);
      var snStream = brStream.ReadSNorm16s(len);
      var unStream = brStream.ReadUNorm16s(len);
      var hvStream = brStream.ReadHalves(len);

      for (var i = 0; i < len; ++i) {
        var expSn = Math.Max(s16Samples[i] / 32767f, -1f);
        var expUn = (ushort) s16Samples[i] / 65535f;
        var expHv = (float) BitConverter.UInt16BitsToHalf(halfBits[i]);
        Assert.That(BitConverter.SingleToInt32Bits(sn[i]), Is.EqualTo(BitConverter.SingleToInt32Bits(expSn)));
        Assert.That(BitConverter.SingleToInt32Bits(snStream[i]), Is.EqualTo(BitConverter.SingleToInt32Bits(expSn)));
        Assert.That(BitConverter.SingleToInt32Bits(un[i]), Is.EqualTo(BitConverter.SingleToInt32Bits(expUn)));
        Assert.That(BitConverter.SingleToInt32Bits(unStream[i]), Is.EqualTo(BitConverter.SingleToInt32Bits(expUn)));
        if (float.IsNaN(expHv)) {
          Assert.That(float.IsNaN(hv[i]), Is.True);
          Assert.That(float.IsNaN(hvStream[i]), Is.True);
        } else {
          Assert.That(BitConverter.SingleToInt32Bits(hv[i]), Is.EqualTo(BitConverter.SingleToInt32Bits(expHv)));
          Assert.That(BitConverter.SingleToInt32Bits(hvStream[i]), Is.EqualTo(BitConverter.SingleToInt32Bits(expHv)));
        }
      }
    }
  }

  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public void TestInt24AndOppositeEndianBulkArraysAtUnalignedOffsets(
      Endianness endianness) {
    int[] int24s = [-8388608, -1, 0, 1, 123456, -654321, 8388607, 42, -42];
    for (var len = 1; len <= int24s.Length; ++len) {
      using var bw = new SchemaBinaryWriter(endianness);
      for (var i = 0; i < len; ++i) {
        bw.WriteInt24(int24s[i]);
      }

      // Tight buffer with exact 3*len bytes (ensures zero OOB reads on unaligned uint load)
      var exact = bw.ToArray();
      using var br = new SchemaBinaryReader(exact, endianness);
      CollectionAssert.AreEqual(int24s.AsSpan(0, len).ToArray(), br.ReadInt24s(len));

      using var brU = new SchemaBinaryReader(exact, endianness);
      var actualU = brU.ReadUInt24s(len);
      for (var i = 0; i < len; ++i) {
        Assert.That(actualU[i], Is.EqualTo((uint) (int24s[i] & 0xFFFFFF)));
      }
    }

    // Opposite-endian single-pass multi-byte primitives from unaligned pinned memory
    using var bwUnaligned = new SchemaBinaryWriter(endianness);
    bwUnaligned.WriteByte(0x11);
    bwUnaligned.WriteByte(0x22);
    bwUnaligned.WriteByte(0x33); // +3 offset
    for (var i = 0; i < 19; ++i) {
      bwUnaligned.WriteSingle(i * 1.25f - 5f);
      bwUnaligned.WriteInt16((short) (i - 7));
      bwUnaligned.WriteInt64(i * 1_000_000L - 500_000L);
    }

    var unalignedBytes = bwUnaligned.ToArray();
    using var mgr = new PinnedMgr(unalignedBytes);
    using var brMem = new SchemaBinaryReader(mgr.Memory, endianness);
    brMem.AssertByte(0x11);
    brMem.AssertByte(0x22);
    brMem.AssertByte(0x33);
    for (var i = 0; i < 19; ++i) {
      Assert.That(brMem.ReadSingle(), Is.EqualTo(i * 1.25f - 5f));
      Assert.That(brMem.ReadInt16(), Is.EqualTo((short) (i - 7)));
      Assert.That(brMem.ReadInt64(), Is.EqualTo(i * 1_000_000L - 500_000L));
    }
  }

  [Test]
  public void TestFormattedArrayConversionsSimdAndTailParity() {
    const int n = 23;
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    for (var i = 0; i < n; ++i) {
      bw.WriteByte((byte) (i * 7));
    }
    for (var i = 0; i < n; ++i) {
      bw.WriteSByte((sbyte) (i - 10));
    }
    for (var i = 0; i < n; ++i) {
      bw.WriteInt16((short) (i * 100 - 1000));
    }
    for (var i = 0; i < n; ++i) {
      bw.WriteUInt16((ushort) (i * 100));
    }
    for (var i = 0; i < n; ++i) {
      bw.WriteInt32(i * 10000 - 50000);
    }
    for (var i = 0; i < n; ++i) {
      bw.WriteSingle(i * 0.5f - 3f);
    }

    using var br = new SchemaBinaryReader(bw.ToArray(), Endianness.LittleEndian);
    var bFloats = br.ReadSingles(n, NumberType.Byte);
    var sbFloats = br.ReadSingles(n, NumberType.SByte);
    var s16Floats = br.ReadSingles(n, NumberType.Int16);
    var u16Floats = br.ReadSingles(n, NumberType.UInt16);
    var i32Floats = br.ReadSingles(n, NumberType.Int32);
    var f64s = br.ReadDoubles(n, NumberType.Single);

    for (var i = 0; i < n; ++i) {
      Assert.That(bFloats[i], Is.EqualTo((float) (byte) (i * 7)));
      Assert.That(sbFloats[i], Is.EqualTo((float) (sbyte) (i - 10)));
      Assert.That(s16Floats[i], Is.EqualTo((float) (short) (i * 100 - 1000)));
      Assert.That(u16Floats[i], Is.EqualTo((float) (ushort) (i * 100)));
      Assert.That(i32Floats[i], Is.EqualTo((float) (i * 10000 - 50000)));
      Assert.That(f64s[i], Is.EqualTo((double) (i * 0.5f - 3f)));
    }
  }
}

