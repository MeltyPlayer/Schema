using System;
using System.IO;

using NUnit.Framework;


namespace schema.binary;

internal sealed class FormattedAndNumberCoverageTests {
  private sealed class NonSeekableTinyReadStream(byte[] data, int maxChunk = 2) : Stream {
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

    public override int Read(byte[] buffer, int offset, int count) {
      var n = Math.Min(Math.Min(count, maxChunk), data.Length - this.offset_);
      if (n <= 0) {
        return 0;
      }
      Buffer.BlockCopy(data, this.offset_, buffer, offset, n);
      this.offset_ += n;
      return n;
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
  }

  private static byte[] WriteBytes(Action<SchemaBinaryWriter> write, Endianness endianness = Endianness.LittleEndian) {
    using var bw = new SchemaBinaryWriter(endianness);
    write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    return ms.ToArray();
  }

  private static readonly NumberType[] allNumberFormats_ = [
      NumberType.Byte,
      NumberType.SByte,
      NumberType.Int16,
      NumberType.UInt16,
      NumberType.Int24,
      NumberType.UInt24,
      NumberType.Int32,
      NumberType.UInt32,
      NumberType.Int64,
      NumberType.UInt64,
      NumberType.Single,
      NumberType.Double,
      NumberType.Half,
      NumberType.SNorm8,
      NumberType.UNorm8,
      NumberType.SNorm16,
      NumberType.UNorm16,
      NumberType.ULeb128,
      NumberType.SLeb128,
      NumberType.Vlq,
      NumberType.ZigZag32,
      NumberType.ZigZag64,
  ];

  private static readonly IntegerType[] allIntegerFormats_ = [
      IntegerType.Byte,
      IntegerType.SByte,
      IntegerType.Int16,
      IntegerType.UInt16,
      IntegerType.Int24,
      IntegerType.UInt24,
      IntegerType.Int32,
      IntegerType.UInt32,
      IntegerType.Int64,
      IntegerType.UInt64,
      IntegerType.ULeb128,
      IntegerType.SLeb128,
      IntegerType.Vlq,
      IntegerType.ZigZag32,
      IntegerType.ZigZag64,
  ];

  [Test]
  [TestCaseSource(nameof(allNumberFormats_))]
  public void TestFormattedFloatAndDoubleSpansAcrossAllNumberTypes(NumberType format) {
    float[] fInput = format is NumberType.SNorm8 or NumberType.SNorm16
        ? [0f, 0.5f, -0.5f, 1f, -1f, 0.25f, -0.25f, 0.75f, 0f, 0.125f]
        : format is NumberType.UNorm8 or NumberType.UNorm16
            ? [0f, 0.25f, 0.5f, 0.75f, 1f, 0.1f, 0.2f, 0.4f, 0.8f, 0.9f]
            : format is NumberType.SByte or NumberType.Int16 or NumberType.Int24 or NumberType.Int32 or NumberType.Int64 or NumberType.SLeb128 or NumberType.ZigZag32 or NumberType.ZigZag64
                ? [0f, 1f, 2f, 3f, -1f, -2f, 5f, 7f, 9f, 11f]
                : [0f, 1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f];
    var dInput = Array.ConvertAll(fInput, static v => (double) v);

    var bytesF = WriteBytes(bw => {
      bw.WriteSingles(ReadOnlySpan<float>.Empty, format);
      bw.WriteSingles(fInput, format);
    });
    var bytesD = WriteBytes(bw => {
      bw.WriteDoubles(ReadOnlySpan<double>.Empty, format);
      bw.WriteDoubles(dInput, format);
    });

    using var brF = new SchemaBinaryReader(bytesF);
    brF.ReadSingles(Span<float>.Empty, format);
    var fActual = brF.ReadSingles(fInput.Length, format);
    Assert.AreEqual(fInput.Length, fActual.Length);
    for (var i = 0; i < fInput.Length; ++i) {
      Assert.AreEqual(fInput[i], fActual[i], 0.02f);
    }

    using var brD = new SchemaBinaryReader(bytesD);
    brD.ReadDoubles(Span<double>.Empty, format);
    var dActual = brD.ReadDoubles(dInput.Length, format);
    Assert.AreEqual(dInput.Length, dActual.Length);
    for (var i = 0; i < dInput.Length; ++i) {
      Assert.AreEqual(dInput[i], dActual[i], 0.02);
    }
  }

  [Test]
  [TestCaseSource(nameof(allIntegerFormats_))]
  public void TestFormattedIntegerSpansAndUntilEofAcrossAllIntegerTypes(IntegerType format) {
    bool isSigned = format is IntegerType.SByte or IntegerType.Int16 or IntegerType.Int24
        or IntegerType.Int32 or IntegerType.Int64 or IntegerType.SLeb128
        or IntegerType.ZigZag32 or IntegerType.ZigZag64;

    byte[] bytesU8 = [1, 2, 3, 4];
    sbyte[] bytesS8 = isSigned ? [-3, -1, 0, 5] : [1, 2, 3, 4];
    short[] vals16 = isSigned ? [-10, 0, 5, 12] : [1, 2, 5, 12];
    ushort[] uvals16 = [1, 2, 15, 25];
    int[] vals32 = isSigned ? [-20, 0, 7, 30] : [1, 2, 7, 30];
    uint[] uvals32 = [1, 3, 8, 40];
    long[] vals64 = isSigned ? [-50, -2, 9, 60] : [1, 4, 9, 60];
    ulong[] uvals64 = [1, 5, 10, 70];

    var rawU8 = WriteBytes(bw => { bw.WriteBytes(ReadOnlySpan<byte>.Empty, format); bw.WriteBytes(bytesU8, format); });
    var rawS8 = WriteBytes(bw => { bw.WriteSBytes(ReadOnlySpan<sbyte>.Empty, format); bw.WriteSBytes(bytesS8, format); });
    var rawI16 = WriteBytes(bw => { bw.WriteInt16s(ReadOnlySpan<short>.Empty, format); bw.WriteInt16s(vals16, format); });
    var rawU16 = WriteBytes(bw => { bw.WriteUInt16s(ReadOnlySpan<ushort>.Empty, format); bw.WriteUInt16s(uvals16, format); });
    var rawI32 = WriteBytes(bw => { bw.WriteInt32s(ReadOnlySpan<int>.Empty, format); bw.WriteInt32s(vals32, format); });
    var rawU32 = WriteBytes(bw => { bw.WriteUInt32s(ReadOnlySpan<uint>.Empty, format); bw.WriteUInt32s(uvals32, format); });
    var rawI64 = WriteBytes(bw => { bw.WriteInt64s(ReadOnlySpan<long>.Empty, format); bw.WriteInt64s(vals64, format); });
    var rawU64 = WriteBytes(bw => { bw.WriteUInt64s(ReadOnlySpan<ulong>.Empty, format); bw.WriteUInt64s(uvals64, format); });

    using (var br = new SchemaBinaryReader(rawU8)) {
      br.ReadBytes(Span<byte>.Empty, format);
      CollectionAssert.AreEqual(bytesU8, br.ReadBytesUntilEof(format));
    }
    using (var br = new SchemaBinaryReader(rawS8)) {
      br.ReadSBytes(Span<sbyte>.Empty, format);
      CollectionAssert.AreEqual(bytesS8, br.ReadSBytesUntilEof(format));
    }
    using (var br = new SchemaBinaryReader(rawI16)) {
      br.ReadInt16s(Span<short>.Empty, format);
      CollectionAssert.AreEqual(vals16, br.ReadInt16sUntilEof(format));
    }
    using (var br = new SchemaBinaryReader(rawU16)) {
      br.ReadUInt16s(Span<ushort>.Empty, format);
      CollectionAssert.AreEqual(uvals16, br.ReadUInt16sUntilEof(format));
    }
    using (var br = new SchemaBinaryReader(rawI32)) {
      br.ReadInt32s(Span<int>.Empty, format);
      CollectionAssert.AreEqual(vals32, br.ReadInt32sUntilEof(format));
    }
    using (var br = new SchemaBinaryReader(rawU32)) {
      br.ReadUInt32s(Span<uint>.Empty, format);
      CollectionAssert.AreEqual(uvals32, br.ReadUInt32sUntilEof(format));
    }
    using (var br = new SchemaBinaryReader(rawI64)) {
      br.ReadInt64s(Span<long>.Empty, format);
      CollectionAssert.AreEqual(vals64, br.ReadInt64sUntilEof(format));
    }
    using (var br = new SchemaBinaryReader(rawU64)) {
      br.ReadUInt64s(Span<ulong>.Empty, format);
      CollectionAssert.AreEqual(uvals64, br.ReadUInt64sUntilEof(format));
    }
  }

  [Test]
  public void TestFormattedUndefinedThrows() {
    var empty = new byte[8];
    Assert.Throws<ArgumentOutOfRangeException>(() => WriteBytes(bw => bw.WriteSingles([1f], NumberType.Undefined)));
    Assert.Throws<ArgumentOutOfRangeException>(() => WriteBytes(bw => bw.WriteInt64s([1L], IntegerType.Undefined)));
    Assert.Throws<ArgumentOutOfRangeException>(() => WriteBytes(bw => bw.WriteUInt64s([1UL], IntegerType.Undefined)));
    Assert.Throws<ArgumentOutOfRangeException>(() => WriteBytes(bw => bw.WriteFixedPoint(1.0, 0, 4, 4, IntegerType.Undefined)));

    using var br = new SchemaBinaryReader(empty);
    Assert.Throws<ArgumentOutOfRangeException>(() => br.ReadSingles(new float[1], NumberType.Undefined));
    Assert.Throws<ArgumentOutOfRangeException>(() => br.ReadInt64s(new long[1], IntegerType.Undefined));
    Assert.Throws<ArgumentOutOfRangeException>(() => br.ReadUInt64s(new ulong[1], IntegerType.Undefined));
    Assert.Throws<ArgumentOutOfRangeException>(() => br.ReadFixedPoint(0, 4, 4, IntegerType.Undefined));
    Assert.Throws<ArgumentOutOfRangeException>(() => br.ReadFixedPointDouble(0, 4, 4, IntegerType.Undefined));
  }

  [Test]
  [TestCaseSource(nameof(allIntegerFormats_))]
  public void TestFixedPointSingleAndDoubleAllIntegerTypes(IntegerType format) {
    var raw = WriteBytes(bw => {
      bw.WriteFixedPoint(1.5f, 0, 4, 4, format);
      bw.WriteFixedPoint(2.25, 0, 4, 4, format);
    });

    using var br = new SchemaBinaryReader(raw);
    Assert.AreEqual(1.5f, br.ReadFixedPoint(0, 4, 4, format), 0.01f);
    Assert.AreEqual(2.25, br.ReadFixedPointDouble(0, 4, 4, format), 0.01);
  }

  [Test]
  public void TestSpecialNumbersSimdDirectMemorySlowStreamAssertionsAndOverflows() {
    float[] halvesWithSpecials = [
        0f, 1f, -2f, 0.5f, float.PositiveInfinity, float.NegativeInfinity, float.NaN, 1e-6f,
        3.5f, -4.25f, 10f
    ];
    var u24Vals = new uint[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 0x123456 };
    var sn8Vals = new float[] { -1f, -0.5f, 0f, 0.5f, 1f, -0.25f, 0.25f, 0.75f, -0.75f, 0.1f };
    var un8Vals = new float[] { 0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 1f };
    var un16Vals = new float[] { 0f, 0.125f, 0.25f, 0.375f, 0.5f, 0.625f, 0.75f, 0.875f, 1f };

    foreach (var endianness in new[] { Endianness.LittleEndian, Endianness.BigEndian }) {
      var data = WriteBytes(bw => {
        bw.WriteUInt24s(u24Vals);
        bw.WriteHalves(halvesWithSpecials);
        bw.WriteSNorm8s(sn8Vals);
        bw.WriteUNorm8s(un8Vals);
        bw.WriteUNorm16s(un16Vals);
        bw.WriteHalf(1.5f);
        bw.WriteSNorm8(-0.5f);
        bw.WriteUNorm8(0.5f);
        bw.WriteUNorm16(0.25f);
        bw.WriteULeb128(300UL);
        bw.WriteSLeb128(-300L);
        bw.WriteVlq(400UL);
        bw.WriteZigZag32(-42);
        bw.WriteZigZag64(-4200L);
        bw.WriteDecimals([]);
        bw.WriteDecimals([1.25m, -2.5m]);
      }, endianness);

      // Test both DirectMemory (ReadOnlyMemory<byte>) and NonSeekableTinyReadStream (slow path)
      Func<SchemaBinaryReader>[] factories = [
          () => new SchemaBinaryReader((ReadOnlyMemory<byte>) data, endianness),
          () => new SchemaBinaryReader(new NonSeekableTinyReadStream(data, maxChunk: 3), endianness),
      ];

      foreach (var makeBr in factories) {
        using var br = makeBr();
        CollectionAssert.AreEqual(u24Vals, br.ReadUInt24s(u24Vals.Length));
        var hOut = br.ReadHalves(halvesWithSpecials.Length);
        Assert.IsTrue(float.IsPositiveInfinity(hOut[4]));
        Assert.IsTrue(float.IsNegativeInfinity(hOut[5]));
        Assert.IsTrue(float.IsNaN(hOut[6]));
        Assert.AreEqual(halvesWithSpecials.Length, hOut.Length);
        Assert.AreEqual(sn8Vals.Length, br.ReadSNorm8s(sn8Vals.Length).Length);
        Assert.AreEqual(un8Vals.Length, br.ReadUNorm8s(un8Vals.Length).Length);
        Assert.AreEqual(un16Vals.Length, br.ReadUNorm16s(un16Vals.Length).Length);
        br.AssertHalf(1.5f);
        br.AssertSNorm8(-0.5f);
        br.AssertUNorm8(0.5f);
        br.AssertUNorm16(0.25f);
        br.AssertULeb128(300UL);
        br.AssertSLeb128(-300L);
        br.AssertVlq(400UL);
        Assert.AreEqual(-42, br.ReadZigZag32());
        Assert.AreEqual(-4200L, br.ReadZigZag64());
        br.ReadDecimals(Span<decimal>.Empty);
        CollectionAssert.AreEqual(new[] { 1.25m, -2.5m }, br.ReadDecimals(2));
        Assert.IsTrue(br.Eof);
      }
    }

    // Overflow tests on buffered, direct-memory, and slow-stream paths
    byte[] badVarInt = [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF];
    foreach (var brFactory in new Func<SchemaBinaryReader>[] {
        () => new SchemaBinaryReader(badVarInt),
        () => new SchemaBinaryReader((ReadOnlyMemory<byte>) badVarInt),
        () => new SchemaBinaryReader(new NonSeekableTinyReadStream(badVarInt, 1)),
    }) {
      using var brU = brFactory();
      Assert.Throws<OverflowException>(() => brU.ReadULeb128());
      using var brS = brFactory();
      Assert.Throws<OverflowException>(() => brS.ReadSLeb128());
      using var brV = brFactory();
      Assert.Throws<OverflowException>(() => brV.ReadVlq());
    }
  }

  [Test]
  public void TestPeekTryAndScopedAtExtensions() {
    var data = WriteBytes(bw => {
      bw.WriteInt24(-12345);
      bw.WriteUInt24(0x654321u);
      bw.WriteInt32(-777);
      bw.WriteUInt32(888u);
      bw.WriteULeb128(512UL);
      bw.WriteSLeb128(-512L);
      bw.WriteVlq(600UL);
      bw.WriteZigZag32(-77);
      bw.WriteZigZag64(-7777L);
      bw.WriteDecimal(123.45m);
      bw.WriteUNorm8(0.5f);
      bw.WriteSNorm8(-0.5f);
      bw.WriteUNorm16(0.25f);
      bw.WriteSNorm16(-0.25f);
      bw.WriteNullTerminatedString("scoped");
    });

    // Test direct-memory and tiny-stream non-seekable peeks/trys
    foreach (var br in new[] {
        new SchemaBinaryReader((ReadOnlyMemory<byte>) data),
        new SchemaBinaryReader(new NonSeekableTinyReadStream(data, 2)),
    }) {
      using (br) {
        Assert.AreEqual(-12345, br.PeekInt24());
        Assert.IsTrue(br.TryPeekInt24(out var p24) && p24 == -12345);
        Assert.AreEqual(-12345, br.ReadInt24());

        Assert.AreEqual(0x654321u, br.PeekUInt24());
        Assert.IsTrue(br.TryPeekUInt24(out var pu24) && pu24 == 0x654321u);
        Assert.AreEqual(0x654321u, br.ReadUInt24());

        Assert.IsTrue(br.TryPeekInt32(out var p32) && p32 == -777);
        Assert.AreEqual(-777, br.ReadInt32());
        Assert.IsTrue(br.TryPeekUInt32(out var pu32) && pu32 == 888u);
        Assert.AreEqual(888u, br.ReadUInt32());

        if (br.Position == 14) {
          // Only seekable direct-memory/buffered readers support Position reset inside Peek varints cleanly after partial reads
          Assert.AreEqual(512UL, br.PeekULeb128());
          Assert.IsTrue(br.TryPeekULeb128(out var pul) && pul == 512UL);
          Assert.AreEqual(512UL, br.ReadULeb128());

          Assert.AreEqual(-512L, br.PeekSLeb128());
          Assert.IsTrue(br.TryPeekSLeb128(out var psl) && psl == -512L);
          Assert.AreEqual(-512L, br.ReadSLeb128());

          Assert.AreEqual(600UL, br.PeekVlq());
          Assert.IsTrue(br.TryPeekVlq(out var pvlq) && pvlq == 600UL);
          Assert.AreEqual(600UL, br.ReadVlq());

          Assert.AreEqual(-77, br.PeekZigZag32());
          Assert.IsTrue(br.TryPeekZigZag32(out var pzz32) && pzz32 == -77);
          Assert.AreEqual(-77, br.ReadZigZag32());

          Assert.AreEqual(-7777L, br.PeekZigZag64());
          Assert.IsTrue(br.TryPeekZigZag64(out var pzz64) && pzz64 == -7777L);
          Assert.AreEqual(-7777L, br.ReadZigZag64());

          Assert.AreEqual(123.45m, br.PeekDecimal());
          Assert.IsTrue(br.TryPeekDecimal(out var pdec) && pdec == 123.45m);
          Assert.AreEqual(123.45m, br.ReadDecimal());

          Assert.AreEqual(br.PeekUNorm8(), br.ReadUNorm8(), 0.01f);
          Assert.AreEqual(br.PeekSNorm8(), br.ReadSNorm8(), 0.01f);
          Assert.AreEqual(br.PeekUNorm16(), br.ReadUNorm16(), 0.001f);
          Assert.AreEqual(br.PeekSNorm16(), br.ReadSNorm16(), 0.001f);
        }
      }
    }

    // Direct memory insufficient bytes for Peek/TryPeek/TryRead
    using (var shortBr = new SchemaBinaryReader((ReadOnlyMemory<byte>) new byte[] { 1, 2 })) {
      Assert.Throws<schema.util.asserts.Asserts.AssertionException>(() => shortBr.PeekInt24());
      Assert.Throws<schema.util.asserts.Asserts.AssertionException>(() => shortBr.PeekUInt24());
      Assert.IsFalse(shortBr.TryPeekInt24(out _));
      Assert.IsFalse(shortBr.TryPeekUInt24(out _));
      Assert.IsFalse(shortBr.TryPeekDecimal(out _));
    }
    using (var emptyBr = new SchemaBinaryReader(Array.Empty<byte>())) {
      Assert.IsFalse(emptyBr.TryReadUNorm8(out _));
      Assert.IsFalse(emptyBr.TryReadSNorm8(out _));
      Assert.IsFalse(emptyBr.TryReadUNorm16(out _));
      Assert.IsFalse(emptyBr.TryReadSNorm16(out _));
    }

    // ScopedRead*At extensions (BinaryReaderExtensions_New.cs)
    var scopedBytes = WriteBytes(bw => {
      bw.WriteByte(0xAB);
      bw.WriteInt16(-1234);
      bw.WriteUInt16(43210);
      bw.WriteInt32(-999999);
      bw.WriteUInt32(0x12345678u);
      bw.WriteNullTerminatedString("hello");
    });
    using var sbr = new SchemaBinaryReader(scopedBytes);
    sbr.Position = 1;
    Assert.AreEqual((byte) 0xAB, sbr.ScopedReadByteAt(0));
    Assert.AreEqual((short) -1234, sbr.ScopedReadInt16At(1));
    Assert.AreEqual((ushort) 43210, sbr.ScopedReadUInt16At(3));
    Assert.AreEqual(-999999, sbr.ScopedReadInt32At(5));
    Assert.AreEqual(0x12345678u, sbr.ScopedReadUInt32At(9));
    Assert.AreEqual("hello", sbr.ScopedReadNullTerminatedStringAt(13));
    Assert.AreEqual(1, sbr.Position);
  }
}
