using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

using NUnit.Framework;

using schema.util;
using schema.util.sequences;
using schema.util.streams;


namespace schema.binary;

internal sealed class StreamsStringsAndUtilsCoverageTests {
  private sealed class NonArrayMemoryManager(byte[] data) : MemoryManager<byte> {
    public override Span<byte> GetSpan() => data;
    public override MemoryHandle Pin(int elementIndex = 0) => throw new NotSupportedException();
    public override void Unpin() { }
    protected override void Dispose(bool disposing) { }
  }

  private sealed class SlowChunkStream(byte[] data, int maxRead = 2, bool seekable = false) : Stream {
    private long pos_;
    public bool Disposed { get; private set; }

    public override bool CanRead => true;
    public override bool CanSeek => seekable;
    public override bool CanWrite => false;
    public override long Length => seekable ? data.Length : throw new NotSupportedException();
    public override long Position {
      get => seekable ? this.pos_ : throw new NotSupportedException();
      set {
        if (!seekable) throw new NotSupportedException();
        this.pos_ = value;
      }
    }

    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count) {
      var avail = (int) Math.Min(Math.Min(count, maxRead), data.Length - this.pos_);
      if (avail <= 0) return 0;
      Buffer.BlockCopy(data, (int) this.pos_, buffer, offset, avail);
      this.pos_ += avail;
      return avail;
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    protected override void Dispose(bool disposing) {
      this.Disposed = true;
      base.Dispose(disposing);
    }
  }

  private sealed class CustomIList<T> : IList<T> {
    private readonly List<T> inner_ = [];
    public T this[int index] { get => this.inner_[index]; set => this.inner_[index] = value; }
    public int Count => this.inner_.Count;
    public bool IsReadOnly => false;
    public void Add(T item) => this.inner_.Add(item);
    public void Clear() => this.inner_.Clear();
    public bool Contains(T item) => this.inner_.Contains(item);
    public void CopyTo(T[] array, int arrayIndex) => this.inner_.CopyTo(array, arrayIndex);
    public IEnumerator<T> GetEnumerator() => this.inner_.GetEnumerator();
    public int IndexOf(T item) => this.inner_.IndexOf(item);
    public void Insert(int index, T item) => this.inner_.Insert(index, item);
    public bool Remove(T item) => this.inner_.Remove(item);
    public void RemoveAt(int index) => this.inner_.RemoveAt(index);
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.GetEnumerator();
  }

  private sealed class SampleFastStruct : ISchemaSpanFastMutableReadable, ISchemaSpanFastWritable, IBinaryConvertible {
    public int? FastStaticByteSize => 4;
    public int Value { get; set; }

    public void Read(IBinaryReader br) => this.Value = br.ReadInt32();
    public void Write(IBinaryWriter bw) => bw.WriteInt32(this.Value);

    public bool TryReadFast(ref SchemaSpanReader sr) {
      if (!sr.TryReadInt32(out var v)) return false;
      this.Value = v;
      return true;
    }

    public void WriteFast(ref SchemaSpanWriter sw) => sw.WriteInt32(this.Value);
  }

  private sealed class SampleDynamicFast : ISchemaSpanFastMutableReadable, ISchemaSpanFastWritable, IBinaryConvertible {
    public int? FastStaticByteSize => null;
    public string Name { get; set; } = "";

    public void Read(IBinaryReader br) => this.Name = br.ReadNullTerminatedString();
    public void Write(IBinaryWriter bw) => bw.WriteNullTerminatedString(this.Name);

    public bool TryReadFast(ref SchemaSpanReader sr)
      => sr.TryReadNullTerminatedString(TextEncoding.Utf8, out var s) && (this.Name = s) != null;

    public void WriteFast(ref SchemaSpanWriter sw) => sw.WriteNullTerminatedString(this.Name, TextEncoding.Utf8);
  }

  private sealed class SamplePlainSerializable : IBinaryConvertible {
    public short V { get; set; }
    public void Read(IBinaryReader br) => this.V = br.ReadInt16();
    public void Write(IBinaryWriter bw) => bw.WriteInt16(this.V);
  }

  private sealed class SimpleSeekableReadable(byte[] data) : ISeekableReadableStream {
    private long pos_;
    public void Dispose() { }
    public long Length => data.Length;
    public long Position { get => this.pos_; set => this.pos_ = value; }
    public byte ReadByte() => data[this.pos_++];
    public void ReadIntoBuffer(Span<byte> dst) {
      data.AsSpan((int) this.pos_, dst.Length).CopyTo(dst);
      this.pos_ += dst.Length;
    }
    public int TryToReadIntoBuffer(Span<byte> dst) {
      var n = Math.Min(dst.Length, data.Length - (int) this.pos_);
      if (n <= 0) return 0;
      data.AsSpan((int) this.pos_, n).CopyTo(dst);
      this.pos_ += n;
      return n;
    }
  }

  private sealed class SimpleWritable : IWritableStream {
    public MemoryStream Impl { get; } = new();
    public long Position => this.Impl.Position;
    public void Dispose() => this.Impl.Dispose();
    public void Write(ReadOnlySpan<byte> src) => this.Impl.Write(src);
    public void Write(IReadableStream src) => src.CopyTo((IWritableStream) this);
    public void WriteByte(byte value) => this.Impl.WriteByte(value);
  }

  private static byte[] ToBytes(Action<SchemaBinaryWriter> write, Endianness endianness = Endianness.LittleEndian) {
    using var bw = new SchemaBinaryWriter(endianness);
    write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    return ms.ToArray();
  }

  [Test]
  public void TestStringsUtf16Utf32FixedCharsAndDirectMemoryPaths() {
    var longStr = new string('x', 300);
    var raw = ToBytes(bw => {
      bw.WriteNullTerminatedString(TextEncoding.Utf16, "hi16");
      bw.WriteNullTerminatedString(TextEncoding.Utf16, "");
      bw.WriteNullTerminatedString(TextEncoding.Utf32, "hi32");
      bw.WriteNullTerminatedString(TextEncoding.Utf32, "");
      bw.WriteNullTerminatedString(TextEncoding.Ascii, longStr);
      bw.WriteNullTerminatedString(TextEncoding.Latin1, "café");
      bw.WriteStringWithExactCharCount("abc".AsSpan(), 5);
      bw.WriteStringWithExactCharCount(TextEncoding.Utf8, "hé", 4);
      bw.WriteStringWithExactCharCount(TextEncoding.Utf8, "xy".AsSpan(), 4);
      bw.WriteStringWithExactCharCount(Encoding.Latin1, "ab", 4);
      bw.WriteStringWithExactCharCount(Encoding.Latin1, "cd".AsSpan(), 4);
      bw.WriteStringWithExactCharCount("ef", 5, '_');
      bw.WriteStringWithExactCharCount("gh".AsSpan(), 5, '_');
      bw.WriteStringWithExactCharCount(TextEncoding.Utf8, "ij", 5, '_');
      bw.WriteStringWithExactCharCount(TextEncoding.Utf8, "kl".AsSpan(), 5, '_');
      bw.WriteStringWithExactCharCount(Encoding.Latin1, "mn", 5, '_');
      bw.WriteStringWithExactCharCount(TextEncoding.Utf8, "ignored", 0, '_');
    });

    using var mgr = new NonArrayMemoryManager(raw);
    foreach (var br in new[] {
        new SchemaBinaryReader(raw),
        new SchemaBinaryReader(mgr.Memory),
        new SchemaBinaryReader(new SlowChunkStream(raw, maxRead: 3)),
    }) {
      using (br) {
        Assert.AreEqual("hi16", br.ReadNullTerminatedString(TextEncoding.Utf16));
        Assert.AreEqual(string.Empty, br.ReadNullTerminatedString(TextEncoding.Utf16));
        Assert.AreEqual("hi32", br.ReadNullTerminatedString(TextEncoding.Utf32));
        Assert.AreEqual(string.Empty, br.ReadNullTerminatedString(TextEncoding.Utf32));
        Assert.AreEqual(longStr, br.ReadNullTerminatedString(TextEncoding.Ascii));
        br.AssertNullTerminatedString(TextEncoding.Latin1, "café");
        Assert.AreEqual("abc", br.ReadStringWithExactCharCount(5, '\0', trimPadding: true));
        Assert.AreEqual("hé\0\0", br.ReadStringWithExactCharCount(TextEncoding.Utf8, 4, '\0', trimPadding: false));
        Assert.AreEqual("xy", br.ReadStringWithExactCharCount(TextEncoding.Utf8, 4, '\0', trimPadding: true));
        Assert.AreEqual("ab", br.ReadStringWithExactCharCount(Encoding.Latin1, 4, '\0', trimPadding: true));
        Assert.AreEqual("cd", br.ReadStringWithExactCharCount(Encoding.Latin1, 4, '\0', trimPadding: true));
        Assert.AreEqual("ef", br.ReadStringWithExactCharCount(5, '_', trimPadding: true));
        Assert.AreEqual("gh", br.ReadStringWithExactCharCount(5, '_', trimPadding: true));
        Assert.AreEqual("ij", br.ReadStringWithExactCharCount(TextEncoding.Utf8, 5, '_', trimPadding: true));
        Assert.AreEqual("kl", br.ReadStringWithExactCharCount(TextEncoding.Utf8, 5, '_', trimPadding: true));
        Assert.AreEqual("mn", br.ReadStringWithExactCharCount(Encoding.Latin1, 5, '_', trimPadding: true));
        Assert.AreEqual(string.Empty, br.ReadStringWithExactCharCount(0, '_', trimPadding: true));
      }
    }

    // Unterminated UTF-16 & UTF-32 hitting EOF (array-backed, direct-memory, and short trailing bytes)
    var unterminatedU16 = Encoding.Unicode.GetBytes("ab");
    var unterminatedU32 = Encoding.UTF32.GetBytes("xy");
    using (var u16Mgr = new NonArrayMemoryManager(unterminatedU16)) {
      using var br1 = new SchemaBinaryReader(unterminatedU16);
      Assert.AreEqual("ab", br1.ReadNullTerminatedString(TextEncoding.Utf16));
      using var br2 = new SchemaBinaryReader(u16Mgr.Memory);
      Assert.AreEqual("ab", br2.ReadNullTerminatedString(TextEncoding.Utf16));
      using var br3 = new SchemaBinaryReader(new byte[] { 0x41 });
      Assert.AreEqual(string.Empty, br3.ReadNullTerminatedString(TextEncoding.Utf16));
    }
    using (var br4 = new SchemaBinaryReader(unterminatedU32)) {
      Assert.AreEqual("xy", br4.ReadNullTerminatedString(TextEncoding.Utf32));
      using var br5 = new SchemaBinaryReader(new byte[] { 1, 2 });
      Assert.AreEqual(string.Empty, br5.ReadNullTerminatedString(TextEncoding.Utf32));
    }

    // Invalid exact char count
    using var emptyBr = new SchemaBinaryReader(Array.Empty<byte>());
    Assert.Throws<ArgumentOutOfRangeException>(() => emptyBr.ReadStringWithExactCharCount(-1, '\0'));
    Assert.Throws<schema.util.asserts.Asserts.AssertionException>(() => {
      using var badStrBr = new SchemaBinaryReader("ab"u8.ToArray());
      badStrBr.ReadString(5);
    });
  }

  [Test]
  public void TestDelayedStreamWriterLabelsSubWritersAndOverflowChunks() {
    foreach (var endianness in new[] { Endianness.LittleEndian, Endianness.BigEndian }) {
      using var bw = new SchemaBinaryWriter(endianness);
      var lblByte = bw.CreateLabel();
      var lblSByte = bw.CreateLabel();
      var lblI16 = bw.CreateLabel();
      var lblU16 = bw.CreateLabel();
      var lblI24 = bw.CreateLabel();
      var lblU24 = bw.CreateLabel();
      var lblI32 = bw.CreateLabel();
      var lblU32 = bw.CreateLabel();
      var lblI64 = bw.CreateLabel();
      var lblU64 = bw.CreateLabel();

      bw.MarkLabel(lblByte); bw.WriteByte(1);
      bw.MarkLabel(lblSByte); bw.WriteByte(2);
      bw.MarkLabel(lblI16); bw.WriteByte(3);
      bw.MarkLabel(lblU16); bw.WriteByte(4);
      bw.MarkLabel(lblI24); bw.WriteByte(5);
      bw.MarkLabel(lblU24); bw.WriteByte(6);
      bw.MarkLabel(lblI32); bw.WriteByte(7);
      bw.MarkLabel(lblU32); bw.WriteByte(8);
      bw.MarkLabel(lblI64); bw.WriteByte(9);
      bw.MarkLabel(lblU64); bw.WriteByte(10);

      bw.WritePointerToLabel(IntegerType.Byte, lblByte);
      bw.WritePointerToLabel(IntegerType.SByte, lblSByte);
      bw.WritePointerToLabel(IntegerType.Int16, lblI16);
      bw.WritePointerToLabel(IntegerType.UInt16, lblU16);
      bw.WritePointerToLabel(IntegerType.Int24, lblI24);
      bw.WritePointerToLabel(IntegerType.UInt24, lblU24);
      bw.WritePointerToLabel(IntegerType.Int32, lblI32);
      bw.WritePointerToLabel(IntegerType.UInt32, lblU32);
      bw.WritePointerToLabel(IntegerType.Int64, lblI64);
      bw.WritePointerToLabel(IntegerType.UInt64, lblU64);

      bw.Align(1);
      bw.Align(3); // non-power-of-two align
      bw.Align(3); // delta == 0

      // Force multiple overflow chunks in DelayedContentOutputStream (> 5 * 4096 bytes)
      var big = new byte[24 * 1024];
      big[0] = 0xAA;
      big[^1] = 0xBB;
      bw.WriteBytes(big);

      if (bw.TryBeginSharedWrite(new object(), out var shared)) {
        bw.BeginSharedWrite(shared);
        bw.WriteUInt32(0x11223344u);
        bw.EndSharedWrite(shared);
        bw.AliasLabelToSharedStart(bw.CreateLabel(), shared);
      }

      using var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);
      var bytes = ms.ToArray();
      Assert.Greater(bytes.Length, 24 * 1024);

      // Integer patch overflows
      using var patchBw = new SchemaBinaryWriter(endianness);
      var patch = patchBw.ReservePatch(IntegerType.Byte);
      Assert.Throws<OverflowException>(() => patchBw.ResolvePatch(patch, 300));
    }

    // DelayedContentOutputStream direct TryGetRangeSpan & CopyRangeTo across overflow chunks
    var dcos = new schema.binary.io.DelayedContentOutputStream(null);
    for (var i = 0; i < 40; ++i) {
      dcos.WriteBytes(new byte[5000]);
    }
    Assert.IsTrue(dcos.TryGetRangeSpan(0, 0, out var emptySpan) && emptySpan.IsEmpty);
    Assert.IsTrue(dcos.TryGetRangeSpan(100, 32, out _));
    Assert.IsFalse(dcos.TryGetRangeSpan(0, 150000, out _));
    Assert.IsTrue(dcos.TryGetRangeSpan(150000, 16, out _));
    var rangeDst = new byte[12000];
    dcos.CopyRangeTo(60000, rangeDst);
    dcos.CopyRangeTo(150000, rangeDst.AsSpan(0, 5000));
    Assert.Throws<ArgumentOutOfRangeException>(() => dcos.CopyRangeTo(-1, rangeDst));

    using var badLblBw = new SchemaBinaryWriter();
    var unmarkedLbl = badLblBw.CreateLabel();
    badLblBw.WritePointerToLabel(IntegerType.UInt32, unmarkedLbl);
    Assert.Throws<InvalidOperationException>(() => {
      using var m = new MemoryStream();
      badLblBw.CompleteAndCopyTo(m);
    });
  }

  [Test]
  public void TestReaderResetTransformScopedStreamsAndBufferedStream() {
    var payload = new byte[5000];
    for (var i = 0; i < payload.Length; ++i) payload[i] = (byte) (i & 0xFF);
    var bigPayload = ToBytes(bw => {
      bw.WriteInt32(42);
      bw.WriteBytes(payload);
    });

    using var mgr = new NonArrayMemoryManager(bigPayload);
    var slow1 = new SlowChunkStream(bigPayload, 64, seekable: true);
    var slow2 = new SlowChunkStream(bigPayload, 64, seekable: true);
    using (var br = new SchemaBinaryReader(slow1, leaveOpen: true)) {
      Assert.AreEqual(42, br.ReadInt32());
      br.Reset(slow2, Endianness.LittleEndian, leaveOpen: false);
      Assert.AreEqual(42, br.ReadInt32());
      br.Reset(mgr.Memory, Endianness.LittleEndian);
      Assert.AreEqual(42, br.ReadInt32());
      var readable = new SimpleSeekableReadable(bigPayload);
      br.Reset(readable, Endianness.LittleEndian);
      Assert.AreEqual(42, br.ReadInt32());
    }
    Assert.IsFalse(slow1.Disposed);
    Assert.IsTrue(slow2.Disposed);

    // BeginTransformRead on >4096 buffer, direct memory, and unbounded stream
    using (var brTransform = new SchemaBinaryReader(payload)) {
      brTransform.BeginTransformRead((src, dst) => {
        var span = dst.GetSpan(src.Length);
        src.CopyTo(span);
        dst.Advance(src.Length);
      });
      Assert.AreEqual(payload[0], brTransform.ReadByte());
      brTransform.EndTransformRead();
      Assert.Throws<InvalidOperationException>(() => brTransform.EndTransformRead());
    }

    using (var brDirect = new SchemaBinaryReader(mgr.Memory)) {
      brDirect.BeginTransformRead((src, dst) => {
        var span = dst.GetSpan(src.Length);
        src.CopyTo(span);
        dst.Advance(src.Length);
      });
      Assert.AreEqual(bigPayload[0], brDirect.ReadByte());
      brDirect.EndTransformRead();
    }

    using (var brUnbounded = new SchemaBinaryReader(new SlowChunkStream([1, 2, 3, 4], maxRead: 2, seekable: false))) {
      brUnbounded.BeginTransformRead((src, dst) => {
        var span = dst.GetSpan(src.Length);
        src.CopyTo(span);
        dst.Advance(src.Length);
      });
      Assert.AreEqual((byte) 1, brUnbounded.ReadByte());
      brUnbounded.EndTransformRead();
    }

    // Custom ISeekableReadableStream & StreamExtensions
    var rms = new SimpleSeekableReadable([10, 20, 30, 40]);
    Assert.AreEqual(4L, rms.Length);
    rms.Position = 1;
    Assert.AreEqual((byte) 20, rms.ReadByte());
    Assert.AreEqual(2, StreamExtensions.ReadAllBytes(rms).Length);
    Assert.AreEqual(0, StreamExtensions.ReadAllBytes(rms).Length);
    rms.Position = 0;
    var destMs = new MemoryStream();
    ((IReadableStream) rms).CopyTo(destMs);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 30, 40 }, destMs.ToArray());

    rms.Position = 0;
    using var customWritable = new SimpleWritable();
    ((IReadableStream) rms).CopyTo(customWritable);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 30, 40 }, customWritable.Impl.ToArray());

    destMs.Position = 0;
    using var customWritable2 = new SimpleWritable();
    destMs.CopyTo(customWritable2);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 30, 40 }, customWritable2.Impl.ToArray());

    // EndianBinaryBufferedStream
    using var ebs = new EndianBinaryBufferedStream(Endianness.BigEndian) {
      BaseStream = new SimpleSeekableReadable([0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08]),
    };
    Assert.AreEqual((byte) 0x01, ebs.ReadByte());
    Assert.AreEqual((ushort) 0x0203, ebs.Read<ushort>());
    ebs.FillBuffer(2, 2);
    CollectionAssert.AreEqual(new byte[] { 0x05, 0x04 }, ebs.Buffer.AsSpan(0, 2).ToArray());
    Span<ushort> uArr = stackalloc ushort[1];
    ebs.FillBufferAndReverse(uArr);
    Assert.Throws<ArgumentOutOfRangeException>(() => ebs.FillBuffer(-1));
  }

  [Test]
  public void TestSerializerKnownTypesSequencesUtilAndBitLogic() {
    var fastVal = new SampleFastStruct { Value = 0x12345678 };
    var bytesFast = SchemaSerializer.ToArray(fastVal);
    var abw = new ArrayBufferWriter<byte>();
    SchemaSerializer.Serialize(fastVal, abw);
    CollectionAssert.AreEqual(bytesFast, abw.WrittenSpan.ToArray());
    Assert.IsFalse(SchemaSerializer.TrySerializeFast(fastVal, new byte[2], out var bw0) || bw0 != 0);
    Assert.IsTrue(SchemaSerializer.TrySerializeFast(fastVal, new byte[4], out var bw4) && bw4 == 4);

    Assert.AreEqual(0x12345678, SchemaSerializer.Deserialize<SampleFastStruct>(bytesFast.AsSpan()).Value);
    Assert.AreEqual(0x12345678, SchemaSerializer.Deserialize<SampleFastStruct>((ReadOnlyMemory<byte>) bytesFast).Value);
    var intoTarget = new SampleFastStruct();
    SchemaSerializer.DeserializeInto(bytesFast.AsSpan(), intoTarget);
    Assert.AreEqual(0x12345678, intoTarget.Value);
    intoTarget.Value = 0;
    SchemaSerializer.DeserializeInto((ReadOnlyMemory<byte>) bytesFast, intoTarget);
    Assert.AreEqual(0x12345678, intoTarget.Value);

    var dyn = new SampleDynamicFast { Name = "dynamic" };
    var dynBytes = SchemaSerializer.ToArray(dyn);
    Assert.AreEqual("dynamic", SchemaSerializer.Deserialize<SampleDynamicFast>(dynBytes.AsSpan()).Name);

    var plain = new SamplePlainSerializable { V = 777 };
    var plainAbw = new ArrayBufferWriter<byte>();
    SchemaSerializer.Serialize(plain, plainAbw);
    Assert.AreEqual(777, SchemaSerializer.Deserialize<SamplePlainSerializable>(plainAbw.WrittenSpan).V);

    // Known extensions: System.Half, Int128/UInt128, FixedEndianUnmanagedStructs, UntilEof non-seekable
    Span<ushort> fe = stackalloc ushort[2];
    foreach (var endianness in new[] { Endianness.LittleEndian, Endianness.BigEndian }) {
      var u128 = new UInt128(0x0102030405060708UL, 0x1112131415161718UL);
      var i128 = unchecked((Int128) u128);
      var half = (System.Half) 1.5f;
      var knownRaw = ToBytes(bw => {
        bw.WriteUInt128(u128);
        bw.WriteUInt128s([u128, u128]);
        bw.WriteUInt16(BitConverter.HalfToUInt16Bits(half));
        bw.WriteUInt16(BitConverter.HalfToUInt16Bits(half));
        bw.WriteFixedEndianUnmanagedStructs<ushort>([0x1122, 0x3344], 2, Endianness.BigEndian);
        bw.WriteUnmanagedStructs<ushort>([0x5566, 0x7788], 2);
      }, endianness);

      using var br = new SchemaBinaryReader(knownRaw, endianness);
      Assert.AreEqual(u128, br.PeekUInt128());
      Assert.IsTrue(br.TryPeekUInt128(out var pu128) && pu128 == u128);
      Assert.AreEqual(i128, br.PeekInt128());
      Assert.IsTrue(br.TryPeekInt128(out var pi128) && pi128 == i128);
      br.AssertUInt128(u128);
      CollectionAssert.AreEqual(new[] { u128, u128 }, br.ReadInt128s(2).Select(x => unchecked((UInt128) x)).ToArray());
      Assert.AreEqual(half, br.PeekSystemHalf());
      Assert.IsTrue(br.TryPeekSystemHalf(out var ph) && ph == half);
      Assert.AreEqual(half, br.ReadSystemHalf());
      Assert.AreEqual(1, br.ReadSystemHalves(1).Length);
      br.ReadFixedEndianUnmanagedStructs(fe, 2, Endianness.BigEndian);
      CollectionAssert.AreEqual(new ushort[] { 0x1122, 0x3344 }, fe.ToArray());
      CollectionAssert.AreEqual(new ushort[] { 0x5566, 0x7788 }, br.ReadUnmanagedStructsUntilEof<ushort>(2));
    }

    using (var tinyBr = new SchemaBinaryReader(new byte[] { 1 })) {
      Assert.IsFalse(tinyBr.TryReadSystemHalf(out _));
      Assert.IsFalse(tinyBr.TryPeekSystemHalf(out _));
      Assert.IsFalse(tinyBr.TryReadUInt128(out _));
      Assert.IsFalse(tinyBr.TryReadInt128(out _));
      Assert.IsFalse(tinyBr.TryPeekUInt128(out _));
      Assert.IsFalse(tinyBr.TryPeekInt128(out _));
    }
    using (var nonSeekableUShortBr = new SchemaBinaryReader(new SlowChunkStream([1, 0, 2, 0], maxRead: 2, seekable: false))) {
      CollectionAssert.AreEqual(new ushort[] { 1, 2 }, nonSeekableUShortBr.ReadUnmanagedStructsUntilEof<ushort>(2));
    }

    // SequencesUtil full coverage
    Assert.AreEqual(0, SequencesUtil.CloneAndResizeSequence((ImmutableArray<SamplePlainSerializable>?) null, 0).Length);
    Assert.AreEqual(2, SequencesUtil.CloneAndResizeSequence((ImmutableArray<SamplePlainSerializable>?) null, 2).Length);
    var immRef = ImmutableArray.Create(new SamplePlainSerializable { V = 1 }, new SamplePlainSerializable { V = 2 });
    Assert.AreEqual(1, SequencesUtil.CloneAndResizeSequence((ImmutableArray<SamplePlainSerializable>?) immRef, 1).Length);
    Assert.AreEqual(3, SequencesUtil.CloneAndResizeSequence((ImmutableArray<SamplePlainSerializable>?) immRef, 3).Length);

    IList<int> customIntList = new CustomIList<int> { 1, 2, 3 };
    SequencesUtil.ResizeSequenceInPlace(customIntList, 1);
    SequencesUtil.ResizeSequenceInPlace(customIntList, 3);
    Assert.AreEqual(3, customIntList.Count);

    Assert.AreEqual(0, SequencesUtil.CloneAndResizeSequence((string[]?) null, 0).Length);
    var strArr = SequencesUtil.CloneAndResizeSequence(new[] { "a", "b" }, 4);
    CollectionAssert.AreEqual(new[] { "a", "b", "", "" }, strArr);
    var strImm = SequencesUtil.CloneAndResizeSequence((ImmutableArray<string>?) ImmutableArray.Create("x"), 2);
    CollectionAssert.AreEqual(new[] { "x", "" }, strImm.ToArray());

    IList<string> customStrList = new CustomIList<string> { "a", "b" };
    SequencesUtil.ResizeSequenceInPlace(customStrList, 1);
    SequencesUtil.ResizeSequenceInPlace(customStrList, 3);
    Assert.AreEqual(3, customStrList.Count);
    var strList = new List<string> { "a", "b" };
    SequencesUtil.ResizeSequenceInPlace(strList, 1);
    SequencesUtil.ResizeSequenceInPlace(strList, 3);
    Assert.AreEqual(3, strList.Count);

    IReadOnlyList<SamplePlainSerializable> roList = [new SamplePlainSerializable { V = 5 }];
    Assert.AreEqual(2, SequencesUtil.CloneAndResizeSequence(roList, 2).Count);
    Assert.AreEqual(0, SequencesUtil.CloneAndResizeSequence(roList, 0).Count);
    Assert.AreEqual(2, SequencesUtil.CloneAndResizeSequence((IList<SamplePlainSerializable>?) null, 2).Count);

    // BitLogic edge cases
    Assert.AreEqual(0UL, BitLogic.CreateMask64(0));
    Assert.AreEqual(ulong.MaxValue, BitLogic.CreateMask64(64));
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToUNorm64(double.NaN, 8));
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToSNorm64(double.NaN, 8));
    Assert.AreEqual(1UL, BitLogic.ConvertDoubleToSNorm64(-0.5, 1));
    Assert.AreEqual(1.0, BitLogic.ConvertDoubleToSNorm64(1.0, 64) > 0 ? 1.0 : 0.0);
    Assert.AreEqual(unchecked((ulong) -long.MaxValue), BitLogic.ConvertDoubleToSNorm64(-1.0, 64));
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToSNorm64(0.0, 64));
    Assert.AreEqual(-1.0f, BitLogic.ConvertSNormToSingle(1U, 1));
    Assert.AreEqual(1.0f, BitLogic.ConvertUNormToSingle(255UL, 8));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertDoubleToUNorm64(0.5, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertDoubleToSNorm64(0.5, 65));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertSNormToDouble(0UL, 0));
  }
}
