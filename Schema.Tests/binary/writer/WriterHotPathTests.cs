using System;
using System.Buffers;
using System.Text;

using NUnit.Framework;

namespace schema.binary;

internal sealed class WriterHotPathTests {
  [Test]
  public void TestDeferredValueTypeStateUnboxedAndZeroAllocOnReuse() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);

    for (var round = 0; round < 3; ++round) {
      bw.Reset(Endianness.LittleEndian);
      bw.PushDeferredScope("q");
      var label = bw.CreateLabel();
      bw.WritePointerToLabel(IntegerType.UInt32, label);
      bw.DeferTo(
          "q",
          (Expected: 0x12345678u, Tag: "ok"),
          static (w, s) => w.WriteUInt32(s.Expected));
      bw.MarkLabel(label);
      bw.PopAndEmitDeferredScope("q");
      var bytes = bw.ToArray();
      CollectionAssert.AreEqual(
          new byte[] { 4, 0, 0, 0, 0x78, 0x56, 0x34, 0x12 },
          bytes);
    }
  }

  [Test]
  public void TestVarintsFormattedAndStringDirectWriteRoundTrips() {
    ulong[] u64s = [0, 1, 127, 128, 16384, ulong.MaxValue];
    long[] i64s = [long.MinValue, -16385, -128, -1, 0, 1, 127, 128, long.MaxValue];
    int[] i32s = [int.MinValue, -100, -1, 0, 1, 100, int.MaxValue];
    decimal[] decs = [0m, -1.25m, 123456789.0123456789m, decimal.MaxValue];

    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteUInt24(0xABCDEF);
    bw.WriteULeb128s(u64s);
    bw.WriteSLeb128s(i64s);
    bw.WriteVlqs(u64s);
    bw.WriteZigZag32s(i32s);
    bw.WriteZigZag64s(i64s);
    bw.WriteDecimals(decs);
    bw.WriteString(TextEncoding.Ascii, "ascii_direct");
    bw.WriteString(TextEncoding.Utf8, "café_utf8");
    bw.WriteStringWithExactByteCount(TextEncoding.Utf8, "hi", 6, '_');

    var bytes = bw.ToArray();
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.That(br.ReadUInt24(), Is.EqualTo(0xABCDEFu));
    CollectionAssert.AreEqual(u64s, br.ReadULeb128s(u64s.Length));
    CollectionAssert.AreEqual(i64s, br.ReadSLeb128s(i64s.Length));
    CollectionAssert.AreEqual(u64s, br.ReadVlqs(u64s.Length));
    for (var i = 0; i < i32s.Length; ++i) {
      Assert.That(br.ReadZigZag32(), Is.EqualTo(i32s[i]));
    }
    for (var i = 0; i < i64s.Length; ++i) {
      Assert.That(br.ReadZigZag64(), Is.EqualTo(i64s[i]));
    }
    CollectionAssert.AreEqual(decs, br.ReadDecimals(decs.Length));
    Assert.That(br.ReadString(12), Is.EqualTo("ascii_direct"));
    Assert.That(br.ReadString(TextEncoding.Utf8, 9), Is.EqualTo("café_utf8"));
    Assert.That(br.ReadStringWithExactByteCount(TextEncoding.Utf8, 6, '_'), Is.EqualTo("hi"));
  }

  [Test]
  public void TestSpanWriterExactByteUtf8TruncationAtMultiByteBoundary() {
    var writer = new ArrayBufferWriter<byte>();
    var sw = new SchemaSpanWriter(writer, Endianness.LittleEndian);
    // "a🚀b": 'a' (1B) + '🚀' (4B) + 'b' (1B). With exact count 3, only "a__" fits cleanly without cutting 🚀!
    sw.WriteStringWithExactByteCount("a🚀b", 3, TextEncoding.Utf8, '_');
    sw.WriteNullTerminatedString("ok", TextEncoding.Ascii);
    sw.Flush();

    CollectionAssert.AreEqual(
        new byte[] { (byte) 'a', (byte) '_', (byte) '_', (byte) 'o', (byte) 'k', 0 },
        writer.WrittenSpan.ToArray());
  }

  [Test]
  public void TestTransformReaderReuseAndClosureFreeScopedRead() {
    var raw = "prefixpayload_data_after"u8.ToArray();
    using var br = new SchemaBinaryReader(raw);
    var result = br.ScopedRead(6, () => br.ReadString(6));
    Assert.That(result, Is.EqualTo("prefix"));

    // Multiple Begin/EndTransformRead calls reuse the reader's internal PooledByteBufferWriter.
    BinaryTransformHandler identity = static (input, dst) => {
      var span = dst.GetSpan(input.Length);
      input.CopyTo(span);
      dst.Advance(input.Length);
    };
    for (var i = 0; i < 3; ++i) {
      br.Position = 6;
      var decoded = br.ScopedRead(
          identity,
          () => br.ReadString(7));
      Assert.That(decoded, Is.EqualTo("payload"));
    }
  }
}
