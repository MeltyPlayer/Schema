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

  [Test]
  public void TestChunkIoHelperAndGuardPaths() {
    var emptyMagic = new MagicChunk32<TestChunkPayload>(
        "",
        new TestChunkPayload { Value = 1u, Tag = 2 });
    var emptyRead = RoundTripManual(emptyMagic, () => new MagicChunk32<TestChunkPayload>(""));
    Assert.AreEqual(1u, emptyRead.Data.Value);

    var zeroMagic = new MagicChunk32<TestChunkPayload>(
        "A\0B",
        new TestChunkPayload { Value = 3u, Tag = 4 });
    var zeroRead = RoundTripManual(
        zeroMagic,
        () => new MagicChunk32<TestChunkPayload>("A\0B"));
    Assert.AreEqual(3u, zeroRead.Data.Value);
    Assert.AreEqual(4, zeroRead.Data.Tag);

    var nonAsciiMagic = new MagicChunk32<TestChunkPayload>(
        "A\u00e9",
        new TestChunkPayload { Value = 5u, Tag = 6 });
    Assert.IsNotNull(nonAsciiMagic);

    var sizedTooSmallBytes = new byte[] { 0x01, 0x00, 0x00, 0x00 };
    using var sized16BadBr = new SchemaBinaryReader(new byte[] { 0x01, 0x00 }, Endianness.LittleEndian);
    Assert.Throws<InvalidDataException>(() => new SizedChunk16<TestChunkPayload>(includedHeaderBytes: 4).Read(sized16BadBr));
    using var badBr = new SchemaBinaryReader(sizedTooSmallBytes, Endianness.LittleEndian);
    Assert.Throws<InvalidDataException>(() => new SizedChunk32<TestChunkPayload>(includedHeaderBytes: 8).Read(badBr));
    using var sized64BadBr = new SchemaBinaryReader(new byte[8], Endianness.LittleEndian);
    Assert.Throws<InvalidDataException>(() => new SizedChunk64<TestChunkPayload>(includedHeaderBytes: 1).Read(sized64BadBr));

    var sized16Valid = RoundTripManual(
        new SizedChunk16<TestChunkPayload>(new TestChunkPayload { Value = 7u, Tag = 8 }, includedHeaderBytes: 2),
        () => new SizedChunk16<TestChunkPayload>(includedHeaderBytes: 2));
    Assert.AreEqual(7, sized16Valid.Size);
    Assert.AreEqual(7u, sized16Valid.Data.Value);

    var sized64Valid = RoundTripManual(
        new SizedChunk64<TestChunkPayload>(new TestChunkPayload { Value = 9u, Tag = 10 }, includedHeaderBytes: 8),
        () => new SizedChunk64<TestChunkPayload>(includedHeaderBytes: 8));
    Assert.AreEqual(13ul, sized64Valid.Size);
    Assert.AreEqual(9u, sized64Valid.Data.Value);

    var magic16Valid = RoundTripManual(
        new MagicChunk16<TestChunkPayload>("M16", new TestChunkPayload { Value = 11u, Tag = 12 }, includedHeaderBytes: 2),
        () => new MagicChunk16<TestChunkPayload>("M16", includedHeaderBytes: 2));
    Assert.AreEqual(7, magic16Valid.Size);
    Assert.AreEqual(11u, magic16Valid.Data.Value);

    var magic64Valid = RoundTripManual(
        new MagicChunk64<TestChunkPayload>("M64", new TestChunkPayload { Value = 13u, Tag = 14 }, includedHeaderBytes: 8),
        () => new MagicChunk64<TestChunkPayload>("M64", includedHeaderBytes: 8));
    Assert.AreEqual(13ul, magic64Valid.Size);
    Assert.AreEqual(13u, magic64Valid.Data.Value);

    Assert.Throws<ArgumentNullException>(() => _ = new MagicChunk16<TestChunkPayload>(null!));
    Assert.Throws<ArgumentNullException>(() => _ = new MagicChunk16<TestChunkPayload>("AB", (TestChunkPayload) null!));
    Assert.Throws<ArgumentNullException>(() => _ = new MagicChunk32<TestChunkPayload>(null!));
    Assert.Throws<ArgumentNullException>(() => _ = new MagicChunk32<TestChunkPayload>("AB", (TestChunkPayload) null!));
    Assert.Throws<ArgumentNullException>(() => _ = new MagicChunk64<TestChunkPayload>(null!));
    Assert.Throws<ArgumentNullException>(() => _ = new MagicChunk64<TestChunkPayload>("AB", (TestChunkPayload) null!));
    Assert.Throws<ArgumentNullException>(() => _ = new SizedChunk16<TestChunkPayload>(null!));
    Assert.Throws<ArgumentNullException>(() => _ = new SizedChunk32<TestChunkPayload>(null!));
    Assert.Throws<ArgumentNullException>(() => _ = new SizedChunk64<TestChunkPayload>(null!));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MagicChunk16<TestChunkPayload>("AB", -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MagicChunk32<TestChunkPayload>("AB", -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new MagicChunk64<TestChunkPayload>("AB", -1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SizedChunk16<TestChunkPayload>(-1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SizedChunk32<TestChunkPayload>(-1));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new SizedChunk64<TestChunkPayload>(-1));
  }

  [Test]
  public void TestMathTypesAndUnixTimestamp64Members() {
    var v2sA = new Vector2s(1, -2);
    var v2sB = new Vector2s(1, -2);
    var v2sC = new Vector2s(2, -2);
    Assert.IsTrue(v2sA == v2sB && v2sA != v2sC && v2sA.Equals((object) v2sB) && !v2sA.Equals("x"));
    Assert.AreEqual(v2sA.GetHashCode(), v2sB.GetHashCode());
    Assert.AreEqual("<1, -2>", v2sA.ToString());
    Assert.AreEqual(new System.Numerics.Vector2(1, -2), v2sA.ToVector2());

    var v3sA = new Vector3s(1, -2, 3);
    var v3sB = new Vector3s(1, -2, 4);
    Assert.IsTrue(v3sA != v3sB && v3sA == new Vector3s(1, -2, 3) && v3sA.Equals((object) new Vector3s(1, -2, 3)));
    Assert.AreEqual(v3sA.GetHashCode(), new Vector3s(1, -2, 3).GetHashCode());
    Assert.AreEqual("<1, -2, 3>", v3sA.ToString());
    Assert.AreEqual(new System.Numerics.Vector3(1, -2, 3), v3sA.ToVector3());

    var v4sA = new Vector4s(1, -2, 3, -4);
    Assert.IsTrue(v4sA == new Vector4s(1, -2, 3, -4) && v4sA != new Vector4s(1, -2, 3, 5));
    Assert.IsTrue(v4sA.Equals((object) new Vector4s(1, -2, 3, -4)) && !v4sA.Equals(null));
    Assert.AreEqual(v4sA.GetHashCode(), new Vector4s(1, -2, 3, -4).GetHashCode());
    Assert.AreEqual("<1, -2, 3, -4>", v4sA.ToString());
    Assert.AreEqual(new System.Numerics.Vector4(1, -2, 3, -4), v4sA.ToVector4());

    var v2us = new Vector2us(10, 20);
    Assert.IsTrue(v2us == new Vector2us(10, 20) && v2us != new Vector2us(10, 21) && v2us.Equals((object) new Vector2us(10, 20)));
    Assert.AreEqual(v2us.GetHashCode(), new Vector2us(10, 20).GetHashCode());
    Assert.AreEqual("<10, 20>", v2us.ToString());
    Assert.AreEqual(new System.Numerics.Vector2(10, 20), v2us.ToVector2());

    var v3us = new Vector3us(10, 20, 30);
    Assert.IsTrue(v3us == new Vector3us(10, 20, 30) && v3us != new Vector3us(10, 20, 31) && v3us.Equals((object) new Vector3us(10, 20, 30)));
    Assert.AreEqual(v3us.GetHashCode(), new Vector3us(10, 20, 30).GetHashCode());
    Assert.AreEqual("<10, 20, 30>", v3us.ToString());
    Assert.AreEqual(new System.Numerics.Vector3(10, 20, 30), v3us.ToVector3());

    var v4us = new Vector4us(10, 20, 30, 40);
    Assert.IsTrue(v4us == new Vector4us(10, 20, 30, 40) && v4us != new Vector4us(10, 20, 30, 41) && v4us.Equals((object) new Vector4us(10, 20, 30, 40)));
    Assert.AreEqual(v4us.GetHashCode(), new Vector4us(10, 20, 30, 40).GetHashCode());
    Assert.AreEqual("<10, 20, 30, 40>", v4us.ToString());
    Assert.AreEqual(new System.Numerics.Vector4(10, 20, 30, 40), v4us.ToVector4());

    var v2b = new Vector2b(-1, 2);
    Assert.IsTrue(v2b == new Vector2b(-1, 2) && v2b != new Vector2b(-1, 3) && v2b.Equals((object) new Vector2b(-1, 2)));
    Assert.AreEqual(v2b.GetHashCode(), new Vector2b(-1, 2).GetHashCode());
    Assert.AreEqual("<-1, 2>", v2b.ToString());
    Assert.AreEqual(new System.Numerics.Vector2(-1, 2), v2b.ToVector2());

    var v3b = new Vector3b(-1, 2, -3);
    Assert.IsTrue(v3b == new Vector3b(-1, 2, -3) && v3b != new Vector3b(-1, 2, 4) && v3b.Equals((object) new Vector3b(-1, 2, -3)));
    Assert.AreEqual(v3b.GetHashCode(), new Vector3b(-1, 2, -3).GetHashCode());
    Assert.AreEqual("<-1, 2, -3>", v3b.ToString());
    Assert.AreEqual(new System.Numerics.Vector3(-1, 2, -3), v3b.ToVector3());

    var v4b = new Vector4b(-1, 2, -3, 4);
    Assert.IsTrue(v4b == new Vector4b(-1, 2, -3, 4) && v4b != new Vector4b(-1, 2, -3, 5) && v4b.Equals((object) new Vector4b(-1, 2, -3, 4)));
    Assert.AreEqual(v4b.GetHashCode(), new Vector4b(-1, 2, -3, 4).GetHashCode());
    Assert.AreEqual("<-1, 2, -3, 4>", v4b.ToString());
    Assert.AreEqual(new System.Numerics.Vector4(-1, 2, -3, 4), v4b.ToVector4());

    var v2i = new Vector2i(-10, 20);
    Assert.IsTrue(v2i == new Vector2i(-10, 20) && v2i != new Vector2i(-10, 21) && v2i.Equals((object) new Vector2i(-10, 20)));
    Assert.AreEqual(v2i.GetHashCode(), new Vector2i(-10, 20).GetHashCode());
    Assert.AreEqual("<-10, 20>", v2i.ToString());
    Assert.AreEqual(new System.Numerics.Vector2(-10, 20), v2i.ToVector2());

    var v3i = new Vector3i(-10, 20, -30);
    Assert.IsTrue(v3i == new Vector3i(-10, 20, -30) && v3i != new Vector3i(-10, 20, 31) && v3i.Equals((object) new Vector3i(-10, 20, -30)));
    Assert.AreEqual(v3i.GetHashCode(), new Vector3i(-10, 20, -30).GetHashCode());
    Assert.AreEqual("<-10, 20, -30>", v3i.ToString());
    Assert.AreEqual(new System.Numerics.Vector3(-10, 20, -30), v3i.ToVector3());

    var v4i = new Vector4i(-10, 20, -30, 40);
    Assert.IsTrue(v4i == new Vector4i(-10, 20, -30, 40) && v4i != new Vector4i(-10, 20, -30, 41) && v4i.Equals((object) new Vector4i(-10, 20, -30, 40)));
    Assert.AreEqual(v4i.GetHashCode(), new Vector4i(-10, 20, -30, 40).GetHashCode());
    Assert.AreEqual("<-10, 20, -30, 40>", v4i.ToString());
    Assert.AreEqual(new System.Numerics.Vector4(-10, 20, -30, 40), v4i.ToVector4());

    var v2d = new Vector2d(1.5, -2.5);
    Assert.IsTrue(v2d == new Vector2d(1.5, -2.5) && v2d != new Vector2d(1.5, 2.5) && v2d.Equals((object) new Vector2d(1.5, -2.5)));
    Assert.AreEqual(v2d.GetHashCode(), new Vector2d(1.5, -2.5).GetHashCode());
    Assert.AreEqual("<1.5, -2.5>", v2d.ToString());
    Assert.AreEqual(new System.Numerics.Vector2(1.5f, -2.5f), v2d.ToVector2());

    var v3d = new Vector3d(1.5, -2.5, 3.5);
    Assert.IsTrue(v3d == new Vector3d(1.5, -2.5, 3.5) && v3d != new Vector3d(1.5, -2.5, 4.5) && v3d.Equals((object) new Vector3d(1.5, -2.5, 3.5)));
    Assert.AreEqual(v3d.GetHashCode(), new Vector3d(1.5, -2.5, 3.5).GetHashCode());
    Assert.AreEqual("<1.5, -2.5, 3.5>", v3d.ToString());
    Assert.AreEqual(new System.Numerics.Vector3(1.5f, -2.5f, 3.5f), v3d.ToVector3());

    var v4d = new Vector4d(1.5, -2.5, 3.5, -4.5);
    Assert.IsTrue(v4d == new Vector4d(1.5, -2.5, 3.5, -4.5) && v4d != new Vector4d(1.5, -2.5, 3.5, 4.5) && v4d.Equals((object) new Vector4d(1.5, -2.5, 3.5, -4.5)));
    Assert.AreEqual(v4d.GetHashCode(), new Vector4d(1.5, -2.5, 3.5, -4.5).GetHashCode());
    Assert.AreEqual("<1.5, -2.5, 3.5, -4.5>", v4d.ToString());
    Assert.AreEqual(new System.Numerics.Vector4(1.5f, -2.5f, 3.5f, -4.5f), v4d.ToVector4());

    var m43Id = Matrix4x3.Identity;
    Assert.AreEqual(System.Numerics.Matrix4x4.Identity, m43Id.ToMatrix4x4());
    Assert.IsTrue(m43Id == Matrix4x3.Identity && m43Id != new Matrix4x3());
    Assert.IsTrue(m43Id.Equals((object) Matrix4x3.Identity) && !m43Id.Equals(null));
    Assert.AreEqual(m43Id.GetHashCode(), Matrix4x3.Identity.GetHashCode());

    var t1 = UnixTimestamp64.FromDateTime(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
    var t2 = UnixTimestamp64.FromMilliseconds(1704067205000);
    Assert.AreEqual(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc), t1.ToDateTimeUtc());
    Assert.AreEqual(1704067205000L, t2.ToUnixTimeMilliseconds());
    Assert.IsTrue(t1 < t2 && t1 <= t2 && t2 > t1 && t2 >= t1 && t1 != t2 && t1 == UnixTimestamp64.FromMilliseconds(1704067200000));
    Assert.IsTrue(t1.Equals((object) new UnixTimestamp64(t1.Seconds)) && !t1.Equals(null));
    Assert.AreEqual(t1.GetHashCode(), new UnixTimestamp64(t1.Seconds).GetHashCode());
    Assert.Less(t1.CompareTo(t2), 0);
  }
}

