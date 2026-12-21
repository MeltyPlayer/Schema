#if NET8_0_OR_GREATER
using System;
using System.Buffers;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;

using NUnit.Framework;

using schema.util;


namespace schema.binary;

internal class SchemaSpanReaderWriterTests {
  [StructLayout(LayoutKind.Sequential, Pack = 1)]
  private struct PackedSample {
    public ushort A;
    public ushort B;
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public void TestGuidParityAndShortBufferReturnsFalse(Endianness endianness) {
    var guid = new Guid("01020304-0506-0708-090a-0b0c0d0e0f10");

    var abw = new ArrayBufferWriter<byte>();
    var sw = new SchemaSpanWriter(abw, endianness);
    sw.WriteGuid(guid);
    sw.Flush();

    using var bw = new SchemaBinaryWriter(endianness);
    bw.WriteGuid(guid);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    CollectionAssert.AreEqual(ms.ToArray(), abw.WrittenSpan.ToArray());

    var sr = new SchemaSpanReader(abw.WrittenSpan, endianness);
    Assert.IsTrue(sr.TryReadGuid(out var actual));
    Assert.AreEqual(guid, actual);
    Assert.IsTrue(sr.Eof);

    var br = new SchemaBinaryReader(ms.ToArray(), endianness);
    Assert.AreEqual(br.ReadGuid(), actual);

    var shortSr = new SchemaSpanReader(abw.WrittenSpan.Slice(0, 15), endianness);
    Assert.IsFalse(shortSr.TryReadGuid(out var failGuid));
    Assert.AreEqual(default(Guid), failGuid);
    Assert.AreEqual(0, shortSr.Position);
  }

  [Test]
  public void TestTrySkipAdvancesOrLeavesPositionUnchanged() {
    ReadOnlySpan<byte> data = [1, 2, 3, 4];
    var sr = new SchemaSpanReader(data);

    Assert.IsTrue(sr.TrySkip(0));
    Assert.AreEqual(0, sr.Position);

    Assert.IsTrue(sr.TrySkip(2));
    Assert.AreEqual(2, sr.Position);

    Assert.IsFalse(sr.TrySkip(3));
    Assert.AreEqual(2, sr.Position);

    Assert.IsTrue(sr.TrySkip(2));
    Assert.IsTrue(sr.Eof);
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public void TestWriteAndTryReadBoolAcrossAllIntegerWidths(Endianness endianness) {
    IntegerType[] widths = [
        IntegerType.Byte, IntegerType.SByte,
        IntegerType.Int16, IntegerType.UInt16,
        IntegerType.Int32, IntegerType.UInt32,
        IntegerType.Int64, IntegerType.UInt64,
    ];

    var abw = new ArrayBufferWriter<byte>();
    var sw = new SchemaSpanWriter(abw, endianness);
    foreach (var width in widths) {
      sw.WriteBool(width, true);
      sw.WriteBool(width, false);
    }
    sw.Flush();

    var sr = new SchemaSpanReader(abw.WrittenSpan, endianness);
    foreach (var width in widths) {
      Assert.IsTrue(sr.TryReadBool(width, out var t));
      Assert.IsTrue(t);
      Assert.IsTrue(sr.TryReadBool(width, out var f));
      Assert.IsFalse(f);
    }
    Assert.IsTrue(sr.Eof);

    // Non-1 non-zero values normalize to true
    var nonCanonical = new SchemaSpanReader([0x7F, 0x00, 0x10], endianness);
    Assert.IsTrue(nonCanonical.TryReadBool(IntegerType.Byte, out var bTrue));
    Assert.IsTrue(bTrue);
    Assert.IsTrue(nonCanonical.TryReadBool(IntegerType.Int16, out var sTrue));
    Assert.IsTrue(sTrue);

    // Short span and invalid width fail cleanly
    var empty = new SchemaSpanReader(ReadOnlySpan<byte>.Empty, endianness);
    foreach (var width in widths) {
      Assert.IsFalse(empty.TryReadBool(width, out var v));
      Assert.IsFalse(v);
    }

    var singleByte = new SchemaSpanReader([1], endianness);
    Assert.IsFalse(singleByte.TryReadBool((IntegerType) 999, out _));
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var writer = new SchemaSpanWriter(new byte[8], endianness);
      writer.WriteBool((IntegerType) 999, true);
    });
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public void TestKnownFloatStructsDirectAndReversed(Endianness endianness) {
    var v2 = new Vector2(1.5f, -2.5f);
    var v3 = new Vector3(3f, -4f, 5.25f);
    var v4 = new Vector4(1f, 2f, -3f, 4f);
    var m32 = new Matrix3x2(1, 2, 3, 4, 5, 6);
    var m44 = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);
    var quat = new Quaternion(0.25f, -0.5f, 0.75f, 1f);

    var abw = new ArrayBufferWriter<byte>();
    var sw = new SchemaSpanWriter(abw, endianness);
    sw.WriteVector2(in v2);
    sw.WriteVector3(in v3);
    sw.WriteVector4(in v4);
    sw.WriteMatrix3x2(in m32);
    sw.WriteMatrix4x4(in m44);
    sw.WriteQuaternion(in quat);
    sw.WriteMatrix3x2(in m32, reverse: true);
    sw.WriteQuaternion(in quat, reverse: true);
    sw.Flush();

    var sr = new SchemaSpanReader(abw.WrittenSpan, endianness);
    Assert.IsTrue(sr.TryReadVector2(out var av2));
    Assert.AreEqual(v2, av2);
    Assert.IsTrue(sr.TryReadVector3(out var av3));
    Assert.AreEqual(v3, av3);
    Assert.IsTrue(sr.TryReadVector4(out var av4));
    Assert.AreEqual(v4, av4);
    Assert.IsTrue(sr.TryReadMatrix3x2(out var am32));
    Assert.AreEqual(m32, am32);
    Assert.IsTrue(sr.TryReadMatrix4x4(out var am44));
    Assert.AreEqual(m44, am44);
    Assert.IsTrue(sr.TryReadQuaternion(out var aquat));
    Assert.AreEqual(quat, aquat);
    Assert.IsTrue(sr.TryReadMatrix3x2(out var rm32, reverse: true));
    Assert.AreEqual(m32, rm32);
    Assert.IsTrue(sr.TryReadQuaternion(out var rquat, reverse: true));
    Assert.AreEqual(quat, rquat);
    Assert.IsTrue(sr.Eof);

    var shortSr = new SchemaSpanReader(abw.WrittenSpan.Slice(0, 4), endianness);
    Assert.IsFalse(shortSr.TryReadMatrix3x2(out _));
    Assert.IsFalse(shortSr.TryReadQuaternion(out _));
    Assert.IsFalse(shortSr.TryReadKnownFloatStruct<Matrix4x4>(out _, reverse: true));
  }

  [Test]
  public void TestSpanStringsAndFixedEndianUnmanagedStructs() {
    var abw = new ArrayBufferWriter<byte>();
    var sw = new SchemaSpanWriter(abw, Endianness.LittleEndian);
    sw.WriteNullTerminatedString("alpha", TextEncoding.Ascii);
    sw.WriteNullTerminatedString("héllo", TextEncoding.Utf8);
    sw.WriteNullTerminatedString("café", TextEncoding.Latin1);
    sw.WriteStringWithExactByteCount("hi", 5, TextEncoding.Ascii, '_');
    sw.WriteStringWithExactByteCount("élan", 6, TextEncoding.Utf8, '\0');

    PackedSample[] samples = [
        new PackedSample { A = 0x1234, B = 0x5678 },
        new PackedSample { A = 0x9ABC, B = 0xDEF0 },
    ];
    sw.WriteUnmanagedStructs<PackedSample>(samples, componentStride: 2, reverse: true);
    sw.WriteFixedEndianUnmanagedStructs<PackedSample>(samples, componentStride: 2, Endianness.BigEndian);
    sw.Flush();

    var sr = new SchemaSpanReader(abw.WrittenSpan, Endianness.LittleEndian);
    Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.Ascii, out var s1));
    Assert.AreEqual("alpha", s1);
    Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.Utf8, out var s2));
    Assert.AreEqual("héllo", s2);
    Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.Latin1, out var s3));
    Assert.AreEqual("café", s3);
    Assert.IsTrue(sr.TryReadStringWithExactByteCount(5, TextEncoding.Ascii, '_', true, out var f1));
    Assert.AreEqual("hi", f1);
    Assert.IsTrue(sr.TryReadStringWithExactByteCount(6, TextEncoding.Utf8, '\0', true, out var f2));
    Assert.AreEqual("élan", f2);

    Span<PackedSample> outRev = stackalloc PackedSample[2];
    Assert.IsTrue(sr.TryReadUnmanagedStructs(outRev, componentStride: 2, reverse: true));
    CollectionAssert.AreEqual(samples, outRev.ToArray());

    Span<PackedSample> outFixedBe = stackalloc PackedSample[2];
    Assert.IsTrue(sr.TryReadFixedEndianUnmanagedStructs(outFixedBe, componentStride: 2, Endianness.BigEndian));
    CollectionAssert.AreEqual(samples, outFixedBe.ToArray());
    Assert.IsTrue(sr.Eof);

    // Unterminated / truncated error cases
    var noNullSr = new SchemaSpanReader("abc"u8);
    Assert.IsFalse(noNullSr.TryReadNullTerminatedString(TextEncoding.Utf8, out _));

    var truncFixedSr = new SchemaSpanReader("abcd"u8);
    Assert.IsFalse(truncFixedSr.TryReadStringWithExactByteCount(5, TextEncoding.Ascii, '\0', true, out _));

    Span<PackedSample> tooMany = stackalloc PackedSample[3];
    var shortStructSr = new SchemaSpanReader([1, 2, 3]);
    Assert.IsFalse(shortStructSr.TryReadFixedEndianUnmanagedStructs(tooMany, 2, Endianness.BigEndian));
  }

  private sealed class BrokenZeroSpanBufferWriter(int spanLen) : IBufferWriter<byte> {
    public void Advance(int count) { }
    public Memory<byte> GetMemory(int sizeHint = 0) => new byte[spanLen];
    public Span<byte> GetSpan(int sizeHint = 0) => new byte[spanLen];
  }

  [Test]
  public void TestGuardsNegativeArgsBadStrideBadAlignmentAndEmptyBufferWriter() {
    ReadOnlySpan<byte> fourBytes = [1, 2, 3, 4];
    var sr = new SchemaSpanReader(fourBytes);
    sr.Position = 4;
    Assert.IsTrue(sr.Eof);
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var s = new SchemaSpanReader([1, 2, 3, 4]);
      s.Position = -1;
    });
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var s = new SchemaSpanReader([1, 2, 3, 4]);
      s.Position = 5;
    });

    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var w = new SchemaSpanWriter(new byte[8]);
      w.AllocateSpan(-1);
    });
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var w = new SchemaSpanWriter(new byte[8]);
      w.WriteStringWithExactByteCount("a", -1, TextEncoding.Ascii, '\0');
    });
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var s = new SchemaSpanReader([1, 2, 3, 4]);
      s.TryReadStringWithExactByteCount(-1, TextEncoding.Ascii, '\0', true, out _);
    });

    // Large and zero alignment
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var s = new SchemaSpanReader([1, 2, 3, 4]);
      s.TryAlign(0);
    });
    var alignSr = new SchemaSpanReader([1, 2, 3, 4, 5, 6], basePosition: 1);
    Assert.IsTrue(alignSr.TryAlign(3)); // absPos 1 -> 3 => skip 2 bytes
    Assert.AreEqual(2, alignSr.Position);
    Assert.IsFalse(alignSr.TryAlign(0x8000_0001u)); // does not overflow signed int

    // Stride validation & 3-byte custom stride reversal
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      Span<ushort> dst = stackalloc ushort[2];
      var s = new SchemaSpanReader([1, 2, 3, 4]);
      s.TryReadUnmanagedStructs(dst, componentStride: 0, reverse: true);
    });
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      Span<ushort> dst = stackalloc ushort[2];
      var s = new SchemaSpanReader([1, 2, 3, 4]);
      s.TryReadFixedEndianUnmanagedStructs(dst, componentStride: -1, Endianness.BigEndian);
    });
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      ReadOnlySpan<ushort> src = [1, 2];
      var w = new SchemaSpanWriter(new byte[8]);
      w.WriteUnmanagedStructs(src, componentStride: 0, reverse: false);
    });
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      Span<byte> oddDst = stackalloc byte[3];
      var s = new SchemaSpanReader([1, 2, 3]);
      s.TryReadUnmanagedStructs(oddDst, componentStride: 2, reverse: true);
    });
    {
      Span<byte> threeDst = stackalloc byte[6];
      var s = new SchemaSpanReader([1, 2, 3, 4, 5, 6]);
      Assert.IsTrue(s.TryReadUnmanagedStructs(threeDst, componentStride: 3, reverse: true));
      CollectionAssert.AreEqual(new byte[] { 3, 2, 1, 6, 5, 4 }, threeDst.ToArray());
    }

    // Broken IBufferWriter returning empty or sub-stride spans fails loudly instead of looping forever
    Assert.Throws<InvalidOperationException>(() => {
      var w = new SchemaSpanWriter(new BrokenZeroSpanBufferWriter(0), initialSizeHint: 0);
      w.WriteBytes([1, 2, 3]);
    });
    Assert.Throws<InvalidOperationException>(() => {
      var w = new SchemaSpanWriter(new BrokenZeroSpanBufferWriter(0), initialSizeHint: 0);
      w.WriteRepeated(0xAA, 4);
    });
    Assert.Throws<InvalidOperationException>(() => {
      var w = new SchemaSpanWriter(new BrokenZeroSpanBufferWriter(1), initialSizeHint: 1);
      w.WriteUnmanagedStructs<ushort>([1, 2], componentStride: 2, reverse: true);
    });
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public void TestUtf16Utf32AndExtendedPadCharParity(Endianness endianness) {
    var abw = new ArrayBufferWriter<byte>();
    var sw = new SchemaSpanWriter(abw, endianness);
    sw.WriteNullTerminatedString(null, TextEncoding.Ascii);
    sw.WriteNullTerminatedString("héllo", TextEncoding.Utf16);
    sw.WriteNullTerminatedString("hi!", TextEncoding.Utf32);
    sw.WriteStringWithExactByteCount("hi", 6, TextEncoding.Latin1, '\u00FF');
    sw.WriteStringWithExactByteCount("a", 5, TextEncoding.Utf8, 'é');
    sw.WriteStringWithExactByteCount("ok", 8, TextEncoding.Utf16, '_');
    sw.WriteStringWithExactByteCount("Z", 12, TextEncoding.Utf32, '!');
    sw.Flush();

    var sr = new SchemaSpanReader(abw.WrittenSpan, endianness);
    Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.Ascii, out var emptyStr));
    Assert.AreEqual(string.Empty, emptyStr);
    Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.Utf16, out var u16));
    Assert.AreEqual("héllo", u16);
    Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.Utf32, out var u32));
    Assert.AreEqual("hi!", u32);
    Assert.IsTrue(sr.TryReadStringWithExactByteCount(6, TextEncoding.Latin1, '\u00FF', true, out var l1));
    Assert.AreEqual("hi", l1);
    Assert.IsTrue(sr.TryReadStringWithExactByteCount(5, TextEncoding.Utf8, 'é', true, out var u8));
    Assert.AreEqual("a", u8);
    Assert.IsTrue(sr.TryReadStringWithExactByteCount(8, TextEncoding.Utf16, '_', true, out var fx16));
    Assert.AreEqual("ok", fx16);
    Assert.IsTrue(sr.TryReadStringWithExactByteCount(12, TextEncoding.Utf32, '!', true, out var fx32));
    Assert.AreEqual("Z", fx32);
    Assert.IsTrue(sr.Eof);
  }

  private sealed class SmallChunkBufferWriter(int maxChunkSize) : IBufferWriter<byte> {
    private readonly MemoryStream stream_ = new();
    private byte[] current_ = [];

    public byte[] WrittenBytes => this.stream_.ToArray();

    public void Advance(int count) {
      if (count > 0) {
        this.stream_.Write(this.current_, 0, count);
      }
    }

    public Memory<byte> GetMemory(int sizeHint = 0) {
      var len = Math.Min(Math.Max(sizeHint, 1), maxChunkSize);
      this.current_ = new byte[len];
      return this.current_;
    }

    public Span<byte> GetSpan(int sizeHint = 0) => this.GetMemory(sizeHint).Span;
  }

  [Test]
  public void TestRemainingSpanReaderWriterPathsAndGuards() {
    System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

    Span<ushort> prims = stackalloc ushort[2];
    foreach (var endianness in new[] { Endianness.LittleEndian, Endianness.BigEndian }) {
      var abw = new ArrayBufferWriter<byte>();
      var sw = new SchemaSpanWriter(abw, endianness, basePosition: -2);
      sw.Align(1);
      sw.Align(3, 0xCC); // negative basePosition -> rem < 0, odd align
      sw.Align(3);      // already aligned (delta == 0)
      sw.WriteBools(ReadOnlySpan<bool>.Empty);
      sw.WriteSByte(-42);
      sw.WriteUInt24(0x123456u);
      sw.WriteSingle(3.25f);
      sw.WriteDouble(-6.5);
      sw.WriteBytes(ReadOnlySpan<byte>.Empty);
      sw.WriteRepeated(0x55, 0);
      sw.WritePrimitives<ushort>([0x1122, 0x3344]);
      sw.WriteUnmanagedStructs<ushort>(ReadOnlySpan<ushort>.Empty, 2);
      sw.WriteFixedEndianUnmanagedStructs<ushort>(ReadOnlySpan<ushort>.Empty, 2, endianness);
      sw.WriteStringWithExactByteCount("ignored", 0, TextEncoding.Ascii, '\0');
      sw.WriteStringWithExactByteCount("abcdef", 3, TextEncoding.Utf8, '\0');
      sw.WriteStringWithExactByteCount("abcdef", 3, TextEncoding.Ascii, '\0');
      sw.WriteStringWithExactByteCount("abcdef", 4, TextEncoding.Utf16, '\0');
      sw.WriteStringWithExactByteCount("h", 5, TextEncoding.Utf16, '_'); // odd trailing byte cleared
      sw.WriteStringWithExactByteCount("a\0b", 6, TextEncoding.Utf16, '\0');
      sw.WriteStringWithExactByteCount("a\0b", 12, TextEncoding.Utf32, '\0');
      sw.WriteNullTerminatedString("test", TextEncoding.Windows1252);
      sw.WriteNullTerminatedString("test", TextEncoding.ShiftJis);
      sw.Flush();

      var sr = new SchemaSpanReader(abw.WrittenSpan, endianness, basePosition: -2);
      Assert.AreEqual(abw.WrittenCount, sr.Length);
      Assert.IsTrue(sr.TryAlign(1));
      Assert.IsTrue(sr.TryAlign(3));
      Assert.IsTrue(sr.TryAlign(3));
      Assert.IsTrue(sr.TryReadBools(Span<bool>.Empty));
      Assert.IsTrue(sr.TryReadSByte(out var sb));
      Assert.AreEqual((sbyte) -42, sb);
      Assert.IsTrue(sr.TryReadUInt24(out var u24));
      Assert.AreEqual(0x123456u, u24);
      Assert.IsTrue(sr.TryReadSingle(out var flt));
      Assert.AreEqual(3.25f, flt);
      Assert.IsTrue(sr.TryReadDouble(out var dbl));
      Assert.AreEqual(-6.5, dbl);
      Assert.IsTrue(sr.TryReadPrimitives(prims));
      CollectionAssert.AreEqual(new ushort[] { 0x1122, 0x3344 }, prims.ToArray());
      Assert.IsTrue(sr.TryReadUnmanagedStructs<ushort>(Span<ushort>.Empty, 2));
      Assert.IsTrue(sr.TryReadFixedEndianUnmanagedStructs<ushort>(Span<ushort>.Empty, 2, endianness));
      Assert.IsTrue(sr.TryReadStringWithExactByteCount(0, TextEncoding.Ascii, '\0', true, out var zeroStr));
      Assert.AreEqual(string.Empty, zeroStr);
      Assert.IsTrue(sr.TryReadStringWithExactByteCount(3, TextEncoding.Utf8, '\0', true, out var u8t));
      Assert.AreEqual("abc", u8t);
      Assert.IsTrue(sr.TryReadStringWithExactByteCount(3, TextEncoding.Ascii, '\0', true, out var ast));
      Assert.AreEqual("abc", ast);
      Assert.IsTrue(sr.TryReadStringWithExactByteCount(4, TextEncoding.Utf16, '\0', true, out var u16t));
      Assert.AreEqual("ab", u16t);
      Assert.IsTrue(sr.TrySkip(5));
      Assert.IsTrue(sr.TryReadStringWithExactByteCount(6, TextEncoding.Utf16, '\0', true, out var u16TrimNull));
      Assert.AreEqual("a", u16TrimNull);
      Assert.IsTrue(sr.TryReadStringWithExactByteCount(12, TextEncoding.Utf32, '\0', true, out var u32TrimNull));
      Assert.AreEqual("a", u32TrimNull);
      Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.Windows1252, out var w1252));
      Assert.AreEqual("test", w1252);
      Assert.IsTrue(sr.TryReadNullTerminatedString(TextEncoding.ShiftJis, out var sjis));
      Assert.AreEqual("test", sjis);
      Assert.IsTrue(sr.Eof);
    }

    // Large writes chunked across a growing IBufferWriter
    var chunkedBw = new SmallChunkBufferWriter(8);
    var bigSw = new SchemaSpanWriter(chunkedBw, Endianness.BigEndian, initialSizeHint: 4);
    bigSw.WriteBytes(new byte[300]);
    bigSw.WriteRepeated(0xAB, 300);
    bigSw.WriteUnmanagedStructs<ulong>([1UL, 2UL, 3UL], componentStride: 8, reverse: true);
    bigSw.Flush();
    Assert.AreEqual(624, chunkedBw.WrittenBytes.Length);

    // Exhaustion & guard errors
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var w = new SchemaSpanWriter(new byte[8]);
      w.Align(0);
    });
    Assert.Throws<SpanDestinationTooSmallException>(() => {
      var w = new SchemaSpanWriter(new byte[2]);
      w.WriteBytes([1, 2, 3, 4]);
    });
    Assert.Throws<SpanDestinationTooSmallException>(() => {
      var w = new SchemaSpanWriter(new byte[2]);
      w.WriteRepeated(1, 4);
    });
    Assert.Throws<SpanDestinationTooSmallException>(() => {
      var w = new SchemaSpanWriter(new byte[2]);
      w.WriteUnmanagedStructs<ushort>([1, 2], 2, reverse: true);
    });

    // Short span read failures for remaining primitives/structs & invalid encoding
    var tinySr = new SchemaSpanReader([1]);
    Assert.IsFalse(tinySr.TryReadUInt24(out _));
    Assert.IsFalse(tinySr.TryReadSingle(out _));
    Assert.IsFalse(tinySr.TryReadDouble(out _));
    Span<byte> twoBytes = stackalloc byte[2];
    Span<ushort> oneUShort = stackalloc ushort[1];
    Span<ulong> oneULong = stackalloc ulong[1];
    Assert.IsFalse(tinySr.TryReadBools(stackalloc bool[2]));
    Assert.IsFalse(tinySr.TryReadPrimitives(oneUShort));
    Assert.IsFalse(tinySr.TryReadUnmanagedStructs(oneUShort, 2));
    var singleSr = new SchemaSpanReader([1, 2]);
    Assert.IsTrue(singleSr.TryReadUnmanagedStructs(twoBytes, 1, reverse: true));
    var eightDst = new ulong[1];
    var longPair = new long[] { 0x0102030405060708L };
    var srEight = new SchemaSpanReader([1, 2, 3, 4, 5, 6, 7, 8], Endianness.BigEndian);
    Assert.IsTrue(srEight.TryReadPrimitives<long>(longPair, reverse: true));
    var srEightUlong = new SchemaSpanReader([1, 2, 3, 4, 5, 6, 7, 8], Endianness.BigEndian);
    Assert.IsTrue(srEightUlong.TryReadUnmanagedStructs<ulong>(eightDst, 8, reverse: true));
    Assert.Throws<ArgumentOutOfRangeException>(() => {
      var s = new SchemaSpanReader([0]);
      s.TryReadNullTerminatedString((TextEncoding) 999, out _);
    });
  }
}
#endif
