using System;
using System.IO;
using System.IO.Compression;
using System.Text;

using NUnit.Framework;

using schema.binary.attributes;


namespace schema.binary.reader;

internal class ReaderWriterParityTests {
  [Test]
  public void TestByteLengthStringReadWriteAndPadChar() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteStringWithExactByteCount(TextEncoding.Utf8, "café", 8, ' ');
    bw.WriteStringWithExactByteCount(TextEncoding.Utf16, "Hi", 8, ' ');
    bw.WriteStringWithExactByteCount(TextEncoding.Utf8, "raw\0\0", 6, ' ');

    Assert.Throws<ArgumentException>(
        () => bw.WriteStringWithExactByteCount(TextEncoding.Utf8, "caféé", 4));
    Assert.Throws<ArgumentException>(
        () => bw.WriteStringWithExactByteCount(TextEncoding.Utf16, "A", 5, ' '));

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();
    Assert.AreEqual(8 + 8 + 6, bytes.Length);
    // "café" in UTF-8 is 5 bytes + 3 ASCII space bytes
    Assert.AreEqual((byte) ' ', bytes[7]);

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.AreEqual("café", br.ReadByteLengthString(TextEncoding.Utf8, 8, ' '));
    Assert.AreEqual("Hi", br.ReadStringWithExactByteCount(TextEncoding.Utf16, 8, ' '));
    Assert.AreEqual("raw\0\0 ", br.ReadByteLengthString(TextEncoding.Utf8, 6, ' ', trimPadding: false));
    Assert.True(br.Eof);
  }

  [Test]
  public void TestWriteLineAndFixedPointReadWrite() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteLine("hello");
    bw.WriteLine(TextEncoding.Utf8, "café");
    bw.WriteLine();
    bw.WriteFixedPoint(-1.5f, 1, 7, 8, IntegerType.Int16);
    bw.WriteFixedPoint(2.25d, 0, 16, 16, IntegerType.UInt32);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    using var br = new SchemaBinaryReader(ms.ToArray(), Endianness.LittleEndian);
    Assert.AreEqual("hello", br.ReadLine());
    Assert.AreEqual("café", br.ReadLine(TextEncoding.Utf8));
    Assert.AreEqual("", br.ReadLine());
    Assert.AreEqual(-1.5f, br.ReadFixedPoint(1, 7, 8, IntegerType.Int16), 1e-4f);
    Assert.AreEqual(2.25d, br.ReadFixedPointDouble(0, 16, 16, IntegerType.UInt32), 1e-6);
    Assert.True(br.Eof);
  }

  [Test]
  public void TestExtendedPeekTryPeekAndTryReadParity() {
    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    bw.WriteULeb128(300UL);
    bw.WriteSLeb128(-12345L);
    bw.WriteVlq(0x3F80UL);
    bw.WriteDecimal(1234.5678m);
    bw.WriteUNorm8(1f);
    bw.WriteSNorm8(-1f);
    bw.WriteUNorm16(0.5f);
    bw.WriteSNorm16(-0.5f);
    bw.WriteHalf(3.5f);
#if NET7_0_OR_GREATER
    bw.WriteUInt128(new UInt128(0x1122334455667788UL, 0x99AABBCCDDEEFF00UL));
    bw.WriteInt128((Int128) (-1234567890123456789L));
#endif
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    using var br = new SchemaBinaryReader(ms.ToArray(), Endianness.BigEndian);

    Assert.True(br.TryPeekULeb128(out var ulebPeek));
    Assert.AreEqual(300UL, ulebPeek);
    Assert.AreEqual(300UL, br.PeekULeb128());
    Assert.True(br.TryReadULeb128(out var ulebVal));
    Assert.AreEqual(300UL, ulebVal);

    Assert.AreEqual(-12345L, br.PeekSLeb128());
    Assert.True(br.TryReadSLeb128(out var slebVal));
    Assert.AreEqual(-12345L, slebVal);

    Assert.True(br.TryPeekVlq(out var vlqPeek));
    Assert.AreEqual(0x3F80UL, vlqPeek);
    Assert.True(br.TryReadVlq(out var vlqVal));
    Assert.AreEqual(0x3F80UL, vlqVal);

    Assert.True(br.TryPeekDecimal(out var decPeek));
    Assert.AreEqual(1234.5678m, decPeek);
    Assert.True(br.TryReadDecimal(out var decVal));
    Assert.AreEqual(1234.5678m, decVal);

    Assert.AreEqual(1f, br.PeekUNorm8(), 1e-3f);
    Assert.True(br.TryReadUNorm8(out var un8));
    Assert.AreEqual(1f, un8, 1e-3f);

    Assert.AreEqual(-1f, br.PeekSNorm8(), 1e-3f);
    Assert.True(br.TryReadSNorm8(out var sn8));
    Assert.AreEqual(-1f, sn8, 1e-3f);

    Assert.True(br.TryPeekUNorm16(out var un16Peek));
    Assert.AreEqual(0.5f, un16Peek, 1e-3f);
    Assert.True(br.TryReadUNorm16(out var un16));
    Assert.AreEqual(0.5f, un16, 1e-3f);

    Assert.AreEqual(-0.5f, br.PeekSNorm16(), 1e-3f);
    Assert.True(br.TryReadSNorm16(out var sn16));
    Assert.AreEqual(-0.5f, sn16, 1e-3f);

#if NET5_0_OR_GREATER
    Assert.True(br.TryPeekSystemHalf(out var halfPeek));
    Assert.AreEqual((System.Half) 3.5f, halfPeek);
    Assert.True(br.TryReadSystemHalf(out var halfVal));
    Assert.AreEqual((System.Half) 3.5f, halfVal);
#else
    Assert.AreEqual(3.5f, br.ReadHalf());
#endif

#if NET7_0_OR_GREATER
    var expectedU128 = new UInt128(0x1122334455667788UL, 0x99AABBCCDDEEFF00UL);
    Assert.True(br.TryPeekUInt128(out var u128Peek));
    Assert.AreEqual(expectedU128, u128Peek);
    Assert.AreEqual(expectedU128, br.PeekUInt128());
    Assert.True(br.TryReadUInt128(out var u128Val));
    Assert.AreEqual(expectedU128, u128Val);

    var expectedI128 = (Int128) (-1234567890123456789L);
    Assert.True(br.TryPeekInt128(out var i128Peek));
    Assert.AreEqual(expectedI128, i128Peek);
    Assert.True(br.TryReadInt128(out var i128Val));
    Assert.AreEqual(expectedI128, i128Val);
#endif

    // Truncated varint & EOF checks restore Position cleanly
    using var truncBr = new SchemaBinaryReader(new byte[] { 0x80 });
    Assert.False(truncBr.TryReadULeb128(out _));
    Assert.AreEqual(0, truncBr.Position);
    Assert.False(truncBr.TryReadSLeb128(out _));
    Assert.AreEqual(0, truncBr.Position);
    Assert.False(truncBr.TryReadVlq(out _));
    Assert.AreEqual(0, truncBr.Position);
    Assert.False(truncBr.TryReadDecimal(out _));
  }

  [Test]
  public void TestForwardOnlyNonSeekableStreamReading() {
    byte[] raw;
    {
      var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      bw.WriteUInt32(0x12345678u);
      bw.Align(8);
      bw.WriteStringWithExactByteCount(TextEncoding.Utf8, "gzip!", 10, ' ');
      bw.WriteLine("line2");
      using var payload = new MemoryStream();
      bw.CompleteAndCopyTo(payload);
      raw = payload.ToArray();
    }

    using var compressed = new MemoryStream();
    using (var gzWrite = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) {
      gzWrite.Write(raw, 0, raw.Length);
    }
    compressed.Position = 0;

    using var gzRead = new GZipStream(compressed, CompressionMode.Decompress);
    Assert.False(gzRead.CanSeek);

    using var br = new SchemaBinaryReader(gzRead, Endianness.LittleEndian);
    Assert.False(br.Eof);
    Assert.Throws<NotSupportedException>(() => _ = br.Length);
    Assert.True(br.TryPeekUInt32(out var peekedMagic));
    Assert.AreEqual(0x12345678u, peekedMagic);
    Assert.AreEqual(0x12345678u, br.ReadUInt32());
    br.Align(8);

    br.ScopedRead(10, () => {
      Assert.AreEqual(10, br.Length - br.Position);
      Assert.AreEqual("gzip!", br.ReadByteLengthString(TextEncoding.Utf8, 10, ' '));
    });

    Assert.AreEqual("line2", br.ReadLine());
    Assert.True(br.Eof);
    Assert.Throws<NotSupportedException>(() => br.Position = 0);
  }
}

