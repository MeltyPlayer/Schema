using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;
using schema.binary.types.color;
using schema.binary.types.data;
using schema.binary.types.math;
using schema.binary.types.time;


namespace schema.binary.types;

public class SchemaTypesAndChunkGuardsTests {
  public sealed class TestChunkPayload : IBinaryConvertible {
    public uint Value { get; set; }
    public byte Tag { get; set; }

    public void Read(IBinaryReader br) {
      this.Value = br.ReadUInt32();
      this.Tag = br.ReadByte();
    }

    public void Write(IBinaryWriter bw) {
      bw.WriteUInt32(this.Value);
      bw.WriteByte(this.Tag);
    }
  }

  [Test]
  public async Task TestSizedAndMagicChunksRoundTripAndNegativeHeaderValidation() {
    var s16 = new SizedChunk16<TestChunkPayload>(
        new TestChunkPayload { Value = 0x11223344u, Tag = 0x55 },
        includedHeaderBytes: 2);
    var s16Read = RoundTripManual(
        s16,
        () => new SizedChunk16<TestChunkPayload>(includedHeaderBytes: 2));
    Assert.AreEqual(7, s16.Size);
    Assert.AreEqual(s16.Data.Value, s16Read.Data.Value);
    Assert.AreEqual(s16.Data.Tag, s16Read.Data.Tag);

    var s32 = new SizedChunk32<TestChunkPayload>(
        new TestChunkPayload { Value = 0xAABBCCDDu, Tag = 0xEE },
        includedHeaderBytes: 4);
    var s32Read = RoundTripManual(
        s32,
        () => new SizedChunk32<TestChunkPayload>(includedHeaderBytes: 4));
    Assert.AreEqual(9u, s32.Size);
    Assert.AreEqual(s32.Data.Value, s32Read.Data.Value);
    Assert.AreEqual(s32.Data.Tag, s32Read.Data.Tag);

    var s64 = new SizedChunk64<TestChunkPayload>(
        new TestChunkPayload { Value = 99u, Tag = 7 },
        includedHeaderBytes: 8);
    var s64Read = RoundTripManual(
        s64,
        () => new SizedChunk64<TestChunkPayload>(includedHeaderBytes: 8));
    Assert.AreEqual(13UL, s64.Size);
    Assert.AreEqual(s64.Data.Value, s64Read.Data.Value);
    Assert.AreEqual(s64.Data.Tag, s64Read.Data.Tag);

    var m16 = new MagicChunk16<TestChunkPayload>(
        "M1",
        new TestChunkPayload { Value = 10u, Tag = 20 },
        includedHeaderBytes: 4);
    var m16Read = RoundTripManual(
        m16,
        () => new MagicChunk16<TestChunkPayload>("M1", includedHeaderBytes: 4));
    Assert.AreEqual(9, m16.Size);
    Assert.AreEqual(m16.Data.Value, m16Read.Data.Value);
    Assert.AreEqual(m16.Data.Tag, m16Read.Data.Tag);

    var m32 = new MagicChunk32<TestChunkPayload>(
        "MAG3",
        new TestChunkPayload { Value = 0xCAFEBABEu, Tag = 1 },
        includedHeaderBytes: 8);
    var m32Read = RoundTripManual(
        m32,
        () => new MagicChunk32<TestChunkPayload>("MAG3", includedHeaderBytes: 8));
    Assert.AreEqual(13u, m32.Size);
    Assert.AreEqual(m32.Data.Value, m32Read.Data.Value);
    Assert.AreEqual(m32.Data.Tag, m32Read.Data.Tag);

    var m64 = new MagicChunk64<TestChunkPayload>(
        "MAG6",
        new TestChunkPayload { Value = 42u, Tag = 2 },
        includedHeaderBytes: 12);
    var m64Read = RoundTripManual(
        m64,
        () => new MagicChunk64<TestChunkPayload>("MAG6", includedHeaderBytes: 12));
    Assert.AreEqual(17UL, m64.Size);
    Assert.AreEqual(m64.Data.Value, m64Read.Data.Value);
    Assert.AreEqual(m64.Data.Tag, m64Read.Data.Tag);

    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SizedChunk16<TestChunkPayload>(-1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SizedChunk32<TestChunkPayload>(-1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SizedChunk64<TestChunkPayload>(-1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MagicChunk16<TestChunkPayload>("AB", -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MagicChunk32<TestChunkPayload>("ABCD", -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MagicChunk64<TestChunkPayload>("ABCD", -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new UnknownChunk(-1));
  }

  private static T RoundTripManual<T>(T value, Func<T> factory)
      where T : IBinaryConvertible {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    value.Write(bw);
    var bytes = bw.ToArray();
    var result = factory();
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    result.Read(br);
    Assert.IsTrue(br.Eof);
    return result;
  }

  [Test]
  public void TestUnknownChunkRoundTripNullDataAndOverflowWithoutScopeLeak() {
    var chunk = new UnknownChunk(
        new FourCc("TEST"),
        [1, 2, 3, 4],
        includedHeaderBytes: 8);
    var readChunk = RoundTripManual(chunk, () => new UnknownChunk(includedHeaderBytes: 8));
    Assert.AreEqual(12u, chunk.Size);
    Assert.AreEqual(chunk.Magic, readChunk.Magic);
    CollectionAssert.AreEqual(chunk.Data, readChunk.Data);

    // Setting Data to null must not throw NullReferenceException on empty Write/Read
    var empty = new UnknownChunk(new FourCc("EMPT"), [9]);
    empty.Data = null!;
    byte[] emptyBytes;
    using (var emptyBw = new SchemaBinaryWriter(Endianness.LittleEndian)) {
      empty.Write(emptyBw);
      emptyBytes = emptyBw.ToArray();
    }
    var parsedEmpty = new UnknownChunk();
    parsedEmpty.Data = null!;
    using (var br = new SchemaBinaryReader(emptyBytes, Endianness.LittleEndian)) {
      parsedEmpty.Read(br);
    }
    Assert.AreEqual(0, parsedEmpty.Data.Length);

    // Oversized UInt32 (> int.MaxValue) must throw OverflowException BEFORE leaving BeginScopedRead open.
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteString("HUGE");
    bw.WriteUInt32(uint.MaxValue);
    bw.WriteUInt32(0x12345678u);
    var badBytes = bw.ToArray();

    using var br2 = new SchemaBinaryReader(badBytes, Endianness.LittleEndian);
    Assert.Throws<OverflowException>(() => new UnknownChunk().Read(br2));
    // Reader can still Dispose cleanly without leaked scope assertions, and position stays right after size
    Assert.AreEqual(0x12345678u, br2.ReadUInt32());
  }

  [Test]
  public void TestSchemaChunkListAndObjectListEnumeratorGuards() {
    var store = new SchemaChunkList<string, object>();
    store.AddWithVersion(new ChunkEntry<string, object>("A", 1));
    store.AddWithVersion(new ChunkEntry<string, object>("B", 2));

    var filtered = ChunkFilteredList<string, object, int>.ForTag(store, "A");
    Assert.AreEqual(1, filtered.Count);

    // default(Enumerator).MoveNext() returns false safely
    ChunkFilteredList<string, object, int>.Enumerator defaultFilteredEnum = default;
    Assert.IsFalse(defaultFilteredEnum.MoveNext());

    ChunkEntryObjectList<string, object>.Enumerator defaultObjEnum = default;
    Assert.IsFalse(defaultObjEnum.MoveNext());

    // Store mutation invalidates active ChunkFilteredList enumerator
    using (var e = filtered.GetEnumerator()) {
      Assert.IsTrue(e.MoveNext());
      Assert.AreEqual(1, e.Current);
      store.AddWithVersion(new ChunkEntry<string, object>("A", 3));
      Assert.Throws<InvalidOperationException>(() => e.MoveNext());
      Assert.Throws<InvalidOperationException>(() => ((System.Collections.IEnumerator) e).Reset());
    }

    // Store mutation invalidates active ChunkEntryObjectList enumerator
    var objList = store.AsObjectList();
    var concreteObjList = (ChunkEntryObjectList<string, object>) objList;
    using (var oe = concreteObjList.GetEnumerator()) {
      Assert.IsTrue(oe.MoveNext());
      store.ClearWithVersion();
      Assert.Throws<InvalidOperationException>(() => oe.MoveNext());
      Assert.Throws<InvalidOperationException>(() => oe.Reset());
    }
  }

  [Test]
  public void TestSchemaBinaryTagHelperBounds() {
    var data = new byte[] { (byte) 'A', (byte) 'B', 0, (byte) 'C', (byte) 'D', (byte) 'E', (byte) 'F', (byte) 'G' };
    using var br = new SchemaBinaryReader(data, Endianness.LittleEndian);

    Assert.AreEqual(0u, SchemaBinaryTagHelper.ReadPackedAsciiTag32(br, 0));
    Assert.AreEqual((uint) ('A' | ('B' << 8)), SchemaBinaryTagHelper.ReadPackedAsciiTag32(br, 4));
    Assert.AreEqual("AB", SchemaBinaryTagHelper.UnpackAsciiTag32((uint) ('A' | ('B' << 8))));

    br.Position = 0;
    Assert.AreEqual(0UL, SchemaBinaryTagHelper.ReadPackedAsciiTag64(br, 0));
    var tag64 = SchemaBinaryTagHelper.ReadPackedAsciiTag64(br, 8);
    Assert.AreEqual("AB", SchemaBinaryTagHelper.UnpackAsciiTag64(tag64));

    Assert.Throws<ArgumentOutOfRangeException>(() => SchemaBinaryTagHelper.ReadPackedAsciiTag32(br, -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => SchemaBinaryTagHelper.ReadPackedAsciiTag32(br, 5));
    Assert.Throws<ArgumentOutOfRangeException>(() => SchemaBinaryTagHelper.ReadPackedAsciiTag64(br, -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => SchemaBinaryTagHelper.ReadPackedAsciiTag64(br, 9));
  }

  [Test]
  public async Task TestUnixTimestampsDosDateTimeMatricesAndColorNaN() {
    var ts64Max = new UnixTimestamp64(long.MaxValue);
    var ts64Min = new UnixTimestamp64(long.MinValue);
    Assert.DoesNotThrow(() => _ = ts64Max.ToString());
    Assert.DoesNotThrow(() => _ = ts64Min.ToString());
    Assert.AreEqual("2024-01-01T00:00:00.0000000+00:00", new UnixTimestamp64(1704067200).ToString());
    await BinarySchemaAssert.WritesAndReadsIdentically(new UnixTimestamp64(1704067200));
    await BinarySchemaAssert.WritesAndReadsIdentically(new UnixTimestamp32(1704067200));

    var dos = DosDateTime.FromDateTime(new DateTime(2025, 12, 20, 14, 30, 10));
    await BinarySchemaAssert.WritesAndReadsIdentically(dos);
    Assert.AreEqual(new DateTime(2025, 12, 20, 14, 30, 10), dos.ToDateTime());

    var m33 = new Matrix3x3(1, 2, 3, 4, 5, 6, 7, 8, 9);
    await BinarySchemaAssert.WritesAndReadsIdentically(m33);
    Assert.AreEqual(m33, m33.Transpose().Transpose());

    var m34 = new Matrix3x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12);
    await BinarySchemaAssert.WritesAndReadsIdentically(m34);
    var m43 = m34.TransposeTo4x3();
    await BinarySchemaAssert.WritesAndReadsIdentically(m43);
    Assert.AreEqual(m34, m43.TransposeTo3x4());

    var color = Rgba32.FromNormalized(float.NaN, 0.5f, 2f, -1f);
    Assert.AreEqual(new Rgba32(0, 128, 255, 0), color);
    await BinarySchemaAssert.WritesAndReadsIdentically(color);
  }
}

