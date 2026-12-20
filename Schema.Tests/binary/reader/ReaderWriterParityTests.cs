using System;
using System.Buffers;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.util.asserts;
using schema.util.streams;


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
    Assert.AreEqual("café", br.ReadStringWithExactByteCount(TextEncoding.Utf8, 8, ' '));
    Assert.AreEqual("Hi", br.ReadStringWithExactByteCount(TextEncoding.Utf16, 8, ' '));
    Assert.AreEqual("raw\0\0 ", br.ReadStringWithExactByteCount(TextEncoding.Utf8, 6, ' ', trimPadding: false));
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
      Assert.AreEqual("gzip!", br.ReadStringWithExactByteCount(TextEncoding.Utf8, 10, ' '));
    });

    Assert.AreEqual("line2", br.ReadLine());
    Assert.True(br.Eof);
    Assert.Throws<NotSupportedException>(() => br.Position = 0);
  }

  [Test]
  public void TestStandardPeekTryPeekAndTryReadParityAndReadableMemory() {
    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    bw.WriteByte(0xAB);
    bw.WriteSByte(-42);
    bw.WriteInt16(-1234);
    bw.WriteUInt16(54321);
    bw.WriteInt24(-123456);
    bw.WriteUInt24(0xABCDEF);
    bw.WriteInt32(-987654321);
    bw.WriteUInt32(0xDEADBEEF);
    bw.WriteInt64(-123456789012345L);
    bw.WriteUInt64(0x0123456789ABCDEFUL);
    bw.WriteHalf(2.5f);
    bw.WriteSingle(-3.25f);
    bw.WriteDouble(1234.5d);
    bw.WriteBytes(new byte[] { 1, 2, 3 });

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    using var memReader = new SchemaBinaryReader(new ReadOnlyMemory<byte>(bytes), Endianness.BigEndian);
    Assert.AreEqual(0xAB, memReader.PeekByte());
    Assert.True(memReader.TryPeekByte(out var b) && b == 0xAB);
    Assert.True(memReader.TryReadByte(out b) && b == 0xAB);

    Assert.AreEqual(-42, memReader.PeekSByte());
    Assert.True(memReader.TryPeekSByte(out var sb) && sb == -42);
    Assert.True(memReader.TryReadSByte(out sb) && sb == -42);

    Assert.AreEqual(-1234, memReader.PeekInt16());
    Assert.True(memReader.TryPeekInt16(out var s) && s == -1234);
    Assert.True(memReader.TryReadInt16(out s) && s == -1234);

    Assert.AreEqual(54321, memReader.PeekUInt16());
    Assert.True(memReader.TryPeekUInt16(out var us) && us == 54321);
    Assert.True(memReader.TryReadUInt16(out us) && us == 54321);

    Assert.AreEqual(-123456, memReader.PeekInt24());
    Assert.True(memReader.TryPeekInt24(out var i24) && i24 == -123456);
    Assert.True(memReader.TryReadInt24(out i24) && i24 == -123456);

    Assert.AreEqual(0xABCDEFu, memReader.PeekUInt24());
    Assert.True(memReader.TryPeekUInt24(out var u24) && u24 == 0xABCDEFu);
    Assert.True(memReader.TryReadUInt24(out u24) && u24 == 0xABCDEFu);

    Assert.AreEqual(-987654321, memReader.PeekInt32());
    Assert.True(memReader.TryPeekInt32(out var i32) && i32 == -987654321);
    Assert.True(memReader.TryReadInt32(out i32) && i32 == -987654321);

    Assert.AreEqual(0xDEADBEEFu, memReader.PeekUInt32());
    Assert.True(memReader.TryPeekUInt32(out var u32) && u32 == 0xDEADBEEFu);
    Assert.True(memReader.TryReadUInt32(out u32) && u32 == 0xDEADBEEFu);

    Assert.AreEqual(-123456789012345L, memReader.PeekInt64());
    Assert.True(memReader.TryPeekInt64(out var i64) && i64 == -123456789012345L);
    Assert.True(memReader.TryReadInt64(out i64) && i64 == -123456789012345L);

    Assert.AreEqual(0x0123456789ABCDEFUL, memReader.PeekUInt64());
    Assert.True(memReader.TryPeekUInt64(out var u64) && u64 == 0x0123456789ABCDEFUL);
    Assert.True(memReader.TryReadUInt64(out u64) && u64 == 0x0123456789ABCDEFUL);

    Assert.AreEqual(2.5f, memReader.PeekHalf(), 1e-3f);
    Assert.True(memReader.TryPeekHalf(out var h) && Math.Abs(h - 2.5f) < 1e-3f);
    Assert.True(memReader.TryReadHalf(out h) && Math.Abs(h - 2.5f) < 1e-3f);

    Assert.AreEqual(-3.25f, memReader.PeekSingle(), 1e-6f);
    Assert.True(memReader.TryPeekSingle(out var f32) && f32 == -3.25f);
    Assert.True(memReader.TryReadSingle(out f32) && f32 == -3.25f);

    Assert.AreEqual(1234.5d, memReader.PeekDouble(), 1e-9d);
    Assert.True(memReader.TryPeekDouble(out var f64) && f64 == 1234.5d);
    Assert.True(memReader.TryReadDouble(out f64) && f64 == 1234.5d);

    Span<byte> peekBuf = stackalloc byte[3];
    memReader.PeekBytes(peekBuf);
    CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, peekBuf.ToArray());
    Span<byte> readBuf = stackalloc byte[3];
    Assert.True(memReader.TryReadBytes(readBuf));
    CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, readBuf.ToArray());
    Assert.True(memReader.Eof);

    Assert.False(memReader.TryReadByte(out _));
    Assert.False(memReader.TryReadSByte(out _));
    Assert.False(memReader.TryReadInt16(out _));
    Assert.False(memReader.TryReadUInt16(out _));
    Assert.False(memReader.TryReadInt24(out _));
    Assert.False(memReader.TryReadUInt24(out _));
    Assert.False(memReader.TryReadInt32(out _));
    Assert.False(memReader.TryReadUInt32(out _));
    Assert.False(memReader.TryReadInt64(out _));
    Assert.False(memReader.TryReadUInt64(out _));
    Assert.False(memReader.TryReadHalf(out _));
    Assert.False(memReader.TryReadSingle(out _));
    Assert.False(memReader.TryReadDouble(out _));
    Assert.False(memReader.TryReadBytes(readBuf));
  }

  [Test]
  public void TestKnownStructBulkAndNumberFormatExtensions() {
    var v2 = new Vector2(1, 2);
    var v3 = new Vector3(3, 4, 5);
    var v4 = new Vector4(6, 7, 8, 9);
    var m32 = new Matrix3x2(1, 2, 3, 4, 5, 6);
    var m44 = Matrix4x4.CreateScale(2f, 3f, 4f);
    var quat = new Quaternion(0, 0, 0, 1);
    var guid = new Guid("11223344-5566-7788-99aa-bbccddeeff00");

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteVector2(v2);
    bw.WriteVector2s([v2]);
    bw.WriteVector3(v3);
    bw.WriteVector3s([v3]);
    bw.WriteVector4(v4);
    bw.WriteVector4s([v4]);
    bw.WriteMatrix3x2(m32);
    bw.WriteMatrix3x2s([m32]);
    bw.WriteMatrix4x4(m44);
    bw.WriteMatrix4x4s([m44]);
    bw.WriteQuaternion(quat);
    bw.WriteQuaternions([quat]);
    bw.WriteGuid(guid);
    bw.WriteGuids([guid]);

    NumberType[] numTypes = [
        NumberType.SByte, NumberType.Byte, NumberType.Int16, NumberType.UInt16,
        NumberType.Int24, NumberType.UInt24, NumberType.Int32, NumberType.UInt32,
        NumberType.Int64, NumberType.UInt64, NumberType.Half, NumberType.Single,
        NumberType.Double, NumberType.SNorm8, NumberType.UNorm8, NumberType.SNorm16, NumberType.UNorm16
    ];
    foreach (var nt in numTypes) {
      var val = nt is NumberType.SNorm8 or NumberType.SNorm16 or NumberType.UNorm8 or NumberType.UNorm16
          ? new Vector2(0f, 1f)
          : new Vector2(1f, 2f);
      bw.WriteVector2(val, nt);
      bw.WriteVector3(new Vector3(val, 0f), nt);
      bw.WriteVector4(new Vector4(val, 0f, 0f), nt);
      bw.WriteQuaternion(new Quaternion(val.X, val.Y, 0f, 0f), nt);
    }

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    using var br = new SchemaBinaryReader(ms.ToArray(), Endianness.LittleEndian);

    br.AssertVector2(v2);
    Assert.AreEqual(v2, br.ReadVector2s(1)[0]);
    br.AssertVector3(v3);
    Assert.AreEqual(v3, br.ReadVector3s(1)[0]);
    br.AssertVector4(v4);
    Assert.AreEqual(v4, br.ReadVector4s(1)[0]);
    br.AssertMatrix3x2(m32);
    Assert.AreEqual(m32, br.ReadMatrix3x2s(1)[0]);
    br.AssertMatrix4x4(m44);
    Assert.AreEqual(m44, br.ReadMatrix4x4s(1)[0]);
    br.AssertQuaternion(quat);
    Assert.AreEqual(quat, br.ReadQuaternions(1)[0]);
    br.AssertGuid(guid);
    Assert.AreEqual(guid, br.ReadGuids(1)[0]);

    foreach (var nt in numTypes) {
      var expected = nt is NumberType.SNorm8 or NumberType.SNorm16 or NumberType.UNorm8 or NumberType.UNorm16
          ? new Vector2(0f, 1f)
          : new Vector2(1f, 2f);
      br.AssertVector2(expected, nt);
      br.AssertVector3(new Vector3(expected, 0f), nt);
      br.AssertVector4(new Vector4(expected, 0f, 0f), nt);
      br.AssertQuaternion(new Quaternion(expected.X, expected.Y, 0f, 0f), nt);
    }
    Assert.True(br.Eof);
  }

  [Test]
  public void TestEndianBinaryBufferedStreamAndSchemaPrimitiveTypeExtensions() {
    var bytes = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 };
    var rs = new ReadableStream(new MemoryStream(bytes));
    var eb = new EndianBinaryBufferedStream(Endianness.BigEndian) { BaseStream = rs };

    Span<ushort> shorts = stackalloc ushort[4];
    eb.FillBufferAndReverse(shorts);
    CollectionAssert.AreEqual(new ushort[] { 0x0102, 0x0304, 0x0506, 0x0708 }, shorts.ToArray());

    rs.Position = 0;
    eb.FillBuffer(8, optStride: 4);
    Assert.AreEqual(0x01, eb.Buffer[3]);

    rs.Position = 0;
    eb.FillBuffer(6, optStride: 3);
    Assert.AreEqual(0x01, eb.Buffer[2]);

    eb.PushMemberEndianness(Endianness.LittleEndian);
    rs.Position = 0;
    eb.FillBuffer(4, optStride: 2);
    Assert.AreEqual(0x01, eb.Buffer[0]);
    eb.PopEndianness();

    foreach (SchemaPrimitiveType p in Enum.GetValues(typeof(SchemaPrimitiveType))) {
      _ = p.CanBeReadAsNumber();
      _ = p.CanBeReadAsInteger();
      _ = p.GetUnderlyingPrimitiveType();
      try { _ = p.AsNumberType(); } catch (ArgumentOutOfRangeException) { }
      try { _ = p.AsIntegerType(); } catch (ArgumentOutOfRangeException) { }
    }
  }

  [Test]
  public void TestWriteAndReadArrayOverloadsAndDynamicInt64() {
    foreach (var endianness in new[] { Endianness.LittleEndian, Endianness.BigEndian }) {
      var bw = new SchemaBinaryWriter(endianness);
      bw.WriteRepeated(0xAB, 0);
      bw.WriteRepeated(0xCD, 3);
      bw.WriteSBytes([-1, 0, 127]);
      bw.WriteInt16s([-1000, 1000]);
      bw.WriteUInt16s([0x1234, 0xABCD]);
      bw.WriteInt32s([-100000, 100000]);
      bw.WriteUInt32s([0x12345678u, 0x9ABCDEF0u]);
      bw.WriteInt64s([-1234567890123L, 1234567890123L]);
      bw.WriteUInt64s([0x0102030405060708UL]);
      bw.WriteSingles([-1.5f, 2.25f]);
      bw.WriteDoubles([-3.5d, 4.75d]);

      IntegerType[] kinds = [
          IntegerType.Byte, IntegerType.SByte,
          IntegerType.Int16, IntegerType.UInt16,
          IntegerType.Int24, IntegerType.UInt24,
          IntegerType.Int32, IntegerType.UInt32,
          IntegerType.Int64, IntegerType.UInt64,
          IntegerType.ULeb128, IntegerType.SLeb128,
          IntegerType.Vlq, IntegerType.ZigZag32, IntegerType.ZigZag64,
      ];
      foreach (var kind in kinds) {
        bw.WriteInt64(kind, 7);
        bw.WriteUInt64(kind, 9);
      }

      Assert.Throws<ArgumentOutOfRangeException>(() => bw.WriteInt64(IntegerType.Undefined, 0));
      Assert.Throws<ArgumentOutOfRangeException>(() => bw.WriteUInt64(IntegerType.Undefined, 0));

      using var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);

      using var br = new SchemaBinaryReader(ms.ToArray(), endianness);
      CollectionAssert.AreEqual(new byte[] { 0xCD, 0xCD, 0xCD }, br.ReadBytes(3));
      CollectionAssert.AreEqual(new sbyte[] { -1, 0, 127 }, br.ReadSBytes(3));
      CollectionAssert.AreEqual(new short[] { -1000, 1000 }, br.ReadInt16s(2));
      CollectionAssert.AreEqual(new ushort[] { 0x1234, 0xABCD }, br.ReadUInt16s(2));
      CollectionAssert.AreEqual(new int[] { -100000, 100000 }, br.ReadInt32s(2));
      CollectionAssert.AreEqual(new uint[] { 0x12345678u, 0x9ABCDEF0u }, br.ReadUInt32s(2));
      CollectionAssert.AreEqual(new long[] { -1234567890123L, 1234567890123L }, br.ReadInt64s(2));
      CollectionAssert.AreEqual(new ulong[] { 0x0102030405060708UL }, br.ReadUInt64s(1));
      CollectionAssert.AreEqual(new[] { -1.5f, 2.25f }, br.ReadSingles(2));
      CollectionAssert.AreEqual(new[] { -3.5d, 4.75d }, br.ReadDoubles(2));
      foreach (var kind in kinds) {
        Assert.AreEqual(7L, br.ReadInt64(kind));
        Assert.AreEqual(9UL, br.ReadUInt64(kind));
      }
      Assert.True(br.Eof);
    }
  }

  [Test]
  public async Task TestWriterBomTransformsAndAsync() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteBom(Endianness.BigEndian);
    bw.WriteBom(Endianness.LittleEndian);
    bw.WriteBomUInt16(0xFEFF);
    bw.WriteBomUInt16(0xFFFE);
    Assert.Throws<InvalidDataException>(() => bw.WriteBomUInt16(0x1234));

    Assert.Throws<ArgumentNullException>(() => bw.EndTransformWrite(null!));
    Assert.Throws<InvalidOperationException>(() => bw.EndTransformWrite(static (s, o) => o.Write(s)));
    Assert.Throws<ArgumentNullException>(() => bw.ScopedWrite((BinaryTransformHandler) null!, () => { }));
    Assert.Throws<ArgumentNullException>(() => bw.ScopedWrite(static (s, o) => o.Write(s), null!));
    Assert.Throws<ArgumentNullException>(() => bw.ScopedWrite((Stream) null!, () => { }));
    Assert.Throws<ArgumentNullException>(() => bw.ScopedWrite(new MemoryStream(), null!));

    bw.AbortTransformWrite();
    Assert.Throws<InvalidOperationException>(() => bw.ScopedWrite(static (s, o) => o.Write(s), () => {
      throw new InvalidOperationException("boom");
    }));

    bw.ScopedWrite(static (raw, output) => {
      var dst = output.GetSpan(raw.Length);
      for (var i = 0; i < raw.Length; ++i) {
        dst[i] = (byte) (raw[i] ^ 0xFF);
      }
      output.Advance(raw.Length);
    }, () => bw.WriteUInt32(0x11223344u));

    // Large payload (> 4096 bytes) exercises PooledByteBufferWriter growth + non-window TransformRead
    var largePayload = new byte[5000];
    for (var i = 0; i < largePayload.Length; ++i) {
      largePayload[i] = (byte) (i * 31 + 7);
    }
    var largeWriter = new SchemaBinaryWriter(Endianness.LittleEndian);
    largeWriter.ScopedWrite(static (raw, output) => {
      for (var offset = 0; offset < raw.Length; offset += 250) {
        var batch = Math.Min(250, raw.Length - offset);
        var span = output.GetSpan(batch);
        for (var i = 0; i < batch; ++i) {
          span[i] = (byte) (raw[offset + i] ^ 0xA5);
        }
        output.Advance(batch);
      }
    }, () => largeWriter.WriteBytes(largePayload));

    using var largeMs = new MemoryStream();
    await largeWriter.CompleteAndCopyToAsync(largeMs);
    using var largeBr = new SchemaBinaryReader(largeMs.ToArray(), Endianness.LittleEndian);
    var roundTripped = largeBr.ScopedRead(static (raw, output) => {
      var span = output.GetSpan(raw.Length);
      for (var i = 0; i < raw.Length; ++i) {
        span[i] = (byte) (raw[i] ^ 0xA5);
      }
      output.Advance(raw.Length);
    }, () => largeBr.ReadBytes(largePayload.Length));
    CollectionAssert.AreEqual(largePayload, roundTripped);
    Assert.True(largeBr.Eof);

    using var asyncStream = new MemoryStream();
    await bw.CompleteAndCopyToAsync(asyncStream);
    Assert.AreEqual(12, asyncStream.Length);

    var bw2 = new SchemaBinaryWriter();
    bw2.WriteUInt32(0x11223344u);
    var writable = new WritableStream(new MemoryStream());
    await bw2.CompleteAndCopyToAsync(writable);

    var bw3 = new SchemaBinaryWriter();
    bw3.WriteUInt32(0x11223344u);
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    Assert.Throws<OperationCanceledException>(
        () => bw3.CompleteAndCopyToAsync(writable, cts.Token));
  }

  private sealed class SampleDeserializable : IBinaryDeserializable {
    public int Value { get; private set; }
    public void Read(IBinaryReader br) => this.Value = br.ReadInt32();
  }

  private sealed class FailsWithSchemaAssert : IBinaryDeserializable {
    public void Read(IBinaryReader br) {
      br.ReadByte();
      br.AssertByte(0xFF);
    }
  }

  private sealed class FailsWithAsserts : IBinaryDeserializable {
    public void Read(IBinaryReader br) {
      br.ReadByte();
      Asserts.True(false);
    }
  }

  private sealed class FailsWithUnexpected : IBinaryDeserializable {
    public void Read(IBinaryReader br) {
      br.ReadByte();
      throw new InvalidOperationException("unexpected");
    }
  }

  [Test]
  public void TestBinaryReaderNewAndTryReadNewPaths() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteInt32s([10, 20, 30]);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    using var br = new SchemaBinaryReader(ms.ToArray(), Endianness.LittleEndian);
    Assert.AreEqual(10, br.ReadNew<SampleDeserializable>().Value);
    var two = br.ReadNews<SampleDeserializable>(2);
    CollectionAssert.AreEqual(new[] { 20, 30 }, new[] { two[0].Value, two[1].Value });
    Assert.True(br.Eof);

    using var empty = new SchemaBinaryReader([], Endianness.LittleEndian);
    Assert.False(empty.TryReadNew<SampleDeserializable>(out var missing));
    Assert.IsNull(missing);
    Assert.AreEqual(0, empty.Position);

    using var badByte = new SchemaBinaryReader([0x01, 0x02], Endianness.LittleEndian);
    Assert.False(badByte.TryReadNew<FailsWithSchemaAssert>(out _));
    Assert.AreEqual(0, badByte.Position);

    Assert.False(badByte.TryReadNew<FailsWithAsserts>(out _));
    Assert.AreEqual(0, badByte.Position);

    Assert.Throws<InvalidOperationException>(() => badByte.TryReadNew<FailsWithUnexpected>(out _));
    Assert.AreEqual(0, badByte.Position);
  }

  [Test]
  public void TestBulkFormattedAndColumnMajorRoundTrips() {
    const int n = 300; // > stackalloc batch sizes (64, 128, 256)
    foreach (var endianness in new[] { Endianness.LittleEndian, Endianness.BigEndian }) {
      var bw = new SchemaBinaryWriter(endianness);

      var m44s = new Matrix4x4[n];
      var m32s = new Matrix3x2[n];
      var v2s = new Vector2[n];
      var v3s = new Vector3[n];
      var v4s = new Vector4[n];
      var quats = new Quaternion[n];
      var floats = new float[n];
      var doubles = new double[n];
      var ints = new int[n];
      var uints = new uint[n];
      var shorts = new short[n];
      var ushorts = new ushort[n];
      var longs = new long[n];
      var ulongs = new ulong[n];
      var bytes = new byte[n];
      var sbytes = new sbyte[n];

      for (var i = 0; i < n; ++i) {
        m44s[i] = new Matrix4x4(
            i + 1, i + 2, i + 3, i + 4,
            i + 5, i + 6, i + 7, i + 8,
            i + 9, i + 10, i + 11, i + 12,
            i + 13, i + 14, i + 15, i + 16);
        m32s[i] = new Matrix3x2(i + 1, i + 2, i + 3, i + 4, i + 5, i + 6);
        v2s[i] = new Vector2(i - 50, (i % 10) / 10f);
        v3s[i] = new Vector3(0.25f, 0.5f, 0.75f);
        v4s[i] = new Vector4(-0.5f, 0.0f, 0.5f, 1.0f);
        quats[i] = new Quaternion(1f, 2f, -3f, 4f);
        floats[i] = i - 100;
        doubles[i] = (i - 100) * 0.5;
        ints[i] = (i % 200) - 100;
        uints[i] = (uint) (i & 0xFF);
        shorts[i] = (short) ((i % 200) - 100);
        ushorts[i] = (ushort) (i + 1);
        longs[i] = (i - 100) * 1000L;
        ulongs[i] = (ulong) i * 1000UL;
        bytes[i] = (byte) (i & 0xFF);
        sbytes[i] = (sbyte) ((i % 200) - 100);
      }

      bw.WriteMatrix4x4sTransposed(m44s);
      bw.WriteMatrix3x2sTransposed(m32s);
      bw.WriteVector2s(v2s, NumberType.Half);
      bw.WriteVector3s(v3s, NumberType.UNorm8);
      bw.WriteVector4s(v4s, NumberType.SNorm16);
      bw.WriteQuaternions(quats, NumberType.Int16);
      bw.WriteSingles(floats, NumberType.Int32);
      bw.WriteSingles(floats, NumberType.Int64);
      bw.WriteDoubles(doubles, NumberType.Double);
      bw.WriteDoubles(doubles, NumberType.Single);
      bw.WriteDoubles(doubles, NumberType.Half);
      bw.WriteInt32s(ints, IntegerType.SByte);
      bw.WriteInt32s(ints, IntegerType.Int16);
      bw.WriteInt32s(ints, IntegerType.Int24);
      bw.WriteInt32s(ints, IntegerType.Int64);
      bw.WriteInt32s(ints, IntegerType.ZigZag32);
      bw.WriteUInt32s(uints, IntegerType.Byte);
      bw.WriteUInt32s(uints, IntegerType.UInt16);
      bw.WriteUInt32s(uints, IntegerType.UInt24);
      bw.WriteUInt32s(uints, IntegerType.ULeb128);
      bw.WriteInt16s(shorts, IntegerType.SByte);
      bw.WriteUInt16s(ushorts, IntegerType.UInt32);
      bw.WriteInt64s(longs, IntegerType.Int32);
      bw.WriteUInt64s(ulongs, IntegerType.Vlq);
      bw.WriteBytes(bytes, IntegerType.UInt16);
      bw.WriteSBytes(sbytes, IntegerType.Int16);

      using var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);
      using var br = new SchemaBinaryReader(ms.ToArray(), endianness);

      CollectionAssert.AreEqual(m44s, br.ReadMatrix4x4sTransposed(n));
      CollectionAssert.AreEqual(m32s, br.ReadMatrix3x2sTransposed(n));

      var readV2 = br.ReadVector2s(n, NumberType.Half);
      var readV3 = br.ReadVector3s(n, NumberType.UNorm8);
      var readV4 = br.ReadVector4s(n, NumberType.SNorm16);
      var readQuat = br.ReadQuaternions(n, NumberType.Int16);
      for (var i = 0; i < n; ++i) {
        Assert.AreEqual(v2s[i].X, readV2[i].X, 0.1f);
        Assert.AreEqual(v2s[i].Y, readV2[i].Y, 0.01f);
        Assert.AreEqual(v3s[i].X, readV3[i].X, 0.01f);
        Assert.AreEqual(v4s[i].Z, readV4[i].Z, 0.001f);
        Assert.AreEqual(quats[i], readQuat[i]);
      }

      CollectionAssert.AreEqual(floats, br.ReadSingles(n, NumberType.Int32));
      CollectionAssert.AreEqual(floats, br.ReadSingles(n, NumberType.Int64));
      CollectionAssert.AreEqual(doubles, br.ReadDoubles(n, NumberType.Double));
      CollectionAssert.AreEqual(doubles, br.ReadDoubles(n, NumberType.Single));
      CollectionAssert.AreEqual(doubles, br.ReadDoubles(n, NumberType.Half));
      CollectionAssert.AreEqual(ints, br.ReadInt32s(n, IntegerType.SByte));
      CollectionAssert.AreEqual(ints, br.ReadInt32s(n, IntegerType.Int16));
      CollectionAssert.AreEqual(ints, br.ReadInt32s(n, IntegerType.Int24));
      CollectionAssert.AreEqual(ints, br.ReadInt32s(n, IntegerType.Int64));
      CollectionAssert.AreEqual(ints, br.ReadInt32s(n, IntegerType.ZigZag32));
      CollectionAssert.AreEqual(uints, br.ReadUInt32s(n, IntegerType.Byte));
      CollectionAssert.AreEqual(uints, br.ReadUInt32s(n, IntegerType.UInt16));
      CollectionAssert.AreEqual(uints, br.ReadUInt32s(n, IntegerType.UInt24));
      CollectionAssert.AreEqual(uints, br.ReadUInt32s(n, IntegerType.ULeb128));
      CollectionAssert.AreEqual(shorts, br.ReadInt16s(n, IntegerType.SByte));
      CollectionAssert.AreEqual(ushorts, br.ReadUInt16s(n, IntegerType.UInt32));
      CollectionAssert.AreEqual(longs, br.ReadInt64s(n, IntegerType.Int32));
      CollectionAssert.AreEqual(ulongs, br.ReadUInt64s(n, IntegerType.Vlq));
      CollectionAssert.AreEqual(bytes, br.ReadBytes(n, IntegerType.UInt16));
      CollectionAssert.AreEqual(sbytes, br.ReadSBytes(n, IntegerType.Int16));
      Assert.True(br.Eof);
    }
  }

  [Test]
  [TestCase(Endianness.LittleEndian)]
  [TestCase(Endianness.BigEndian)]
  public void TestBomAssertsPeeksVarintAssertsFixedStringAndFlipUnconditional(
      Endianness endianness) {
    var bomBytes = endianness == Endianness.BigEndian
        ? new byte[] { 0xFE, 0xFF, 0x12, 0x34 }
        : new byte[] { 0xFF, 0xFE, 0x34, 0x12 };
    using (var bomBr = new SchemaBinaryReader(bomBytes, endianness.GetOpposite())) {
      bomBr.AssertBom(endianness);
      bomBr.Position = 0;
      Assert.AreEqual(endianness, bomBr.ReadBom());
      var expectedRawCustomBom = endianness == Endianness.BigEndian
          ? (ushort) 0x1234
          : (ushort) 0x3412;
      Assert.AreEqual(expectedRawCustomBom, bomBr.ReadBomUInt16(0x1234));
      bomBr.Position = 2;
      bomBr.AssertBomUInt16(expectedRawCustomBom, 0x1234);
    }

    using (var mismatchBr = new SchemaBinaryReader([0xFE, 0xFF], Endianness.LittleEndian)) {
      Assert.Catch<Exception>(() => mismatchBr.AssertBom(Endianness.LittleEndian));
      mismatchBr.Position = 0;
      Assert.Catch<Exception>(() => mismatchBr.AssertBomUInt16(0xFFFE, 0xFEFF));
    }

    using (var badBomBr = new SchemaBinaryReader([0x00, 0x01])) {
      Assert.Throws<InvalidDataException>(() => badBomBr.ReadBomUInt16());
    }

    var bw = new SchemaBinaryWriter(endianness);
    bw.WriteULeb128(300UL);
    bw.WriteSLeb128(-300L);
    bw.WriteVlq(16385UL);
    bw.WriteZigZag32(-123456);
    bw.WriteZigZag64(-987654321012L);
    bw.WriteDecimal(9876.54321m);
    bw.WriteUNorm8(1f);
    bw.WriteSNorm8(-1f);
    bw.WriteUNorm16(0.5f);
    bw.WriteSNorm16(-0.5f);
    bw.WriteStringWithExactByteCount(TextEncoding.Ascii, "ok", 5, '_');
    bw.WriteStringWithExactByteCount(TextEncoding.Utf8, "hé", 5, ' ');
    bw.WriteStringWithExactByteCount(Encoding.Latin1, "café", 6, '\0');
    bw.WriteBytesAndFlipUnconditional(new byte[] { 0x01, 0x02, 0x03, 0x04 }, 2);

    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var data = ms.ToArray();

    using var br = new SchemaBinaryReader(data, endianness);
    br.AssertULeb128(300UL);
    Assert.True(br.TryPeekSLeb128(out var pSleb) && pSleb == -300L);
    br.AssertSLeb128(-300L);
    Assert.AreEqual(16385UL, br.PeekVlq());
    br.AssertVlq(16385UL);
    Assert.AreEqual(-123456, br.ReadZigZag32());
    Assert.AreEqual(-987654321012L, br.ReadZigZag64());
    Assert.AreEqual(9876.54321m, br.PeekDecimal());
    br.AssertDecimal(9876.54321m);
    Assert.True(br.TryPeekUNorm8(out var pun8));
    Assert.AreEqual(1f, pun8, 1e-3f);
    Assert.AreEqual(1f, br.ReadUNorm8(), 1e-3f);
    Assert.True(br.TryPeekSNorm8(out var psn8));
    Assert.AreEqual(-1f, psn8, 1e-3f);
    Assert.AreEqual(-1f, br.ReadSNorm8(), 1e-3f);
    Assert.AreEqual(0.5f, br.PeekUNorm16(), 1e-3f);
    Assert.AreEqual(0.5f, br.ReadUNorm16(), 1e-3f);
    Assert.True(br.TryPeekSNorm16(out var psn16));
    Assert.AreEqual(-0.5f, psn16, 1e-3f);
    Assert.AreEqual(-0.5f, br.ReadSNorm16(), 1e-3f);

    var strPos = br.Position;
    br.AssertStringWithExactByteCount(5, "ok", '_');
    br.AssertStringWithExactByteCount(TextEncoding.Utf8, 5, "hé", ' ');
    br.AssertStringWithExactByteCount(Encoding.Latin1, 6, "café", '\0');
    CollectionAssert.AreEqual(new byte[] { 0x02, 0x01, 0x04, 0x03 }, br.ReadBytes(4));
    Assert.True(br.Eof);

    // TryPeek at EOF returns false without throwing
    Assert.False(br.TryPeekSLeb128(out _));
    Assert.False(br.TryPeekUNorm8(out _));
    Assert.False(br.TryPeekSNorm8(out _));
    Assert.False(br.TryPeekSNorm16(out _));

    // AssertStringWithExactByteCount mismatch throws
    br.Position = strPos;
    Assert.Catch<Exception>(() => br.AssertStringWithExactByteCount(5, "no", '_'));

#if NET8_0_OR_GREATER
    using var spanBr = new SchemaBinaryReader(new byte[] { 10, 20, 30, 40 }.AsMemory());
    Assert.True(spanBr.TryReadFixedSpan(2, out var s1));
    CollectionAssert.AreEqual(new byte[] { 10, 20 }, s1.ToArray());
    Assert.False(spanBr.TryReadFixedSpan(5, out _));
    Assert.AreEqual(2, spanBr.Position);
#endif
  }
}

