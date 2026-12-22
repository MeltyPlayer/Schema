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

  [Test]
  public async Task TestFourCcDosDateTimeUnixTimestamp32ColorsAndMatricesEquality() {
    var fcc1 = new FourCc((byte) 'A', (byte) 'B', (byte) 'C', (byte) 'D');
    var fcc2 = new FourCc("ABCD");
    Assert.IsTrue(fcc1 == fcc2 && !(fcc1 != fcc2));
    Assert.IsTrue(fcc1.Equals((object) fcc2) && !fcc1.Equals((object) "ABCD"));
    Assert.Throws<ArgumentException>(() => _ = new FourCc((string) null!));

    var dosA = DosDateTime.FromDateTime(new DateTime(2025, 3, 14, 9, 26, 52));
    var dosB = DosDateTime.FromDateTime(new DateTime(2025, 3, 14, 9, 26, 52));
    var dosC = DosDateTime.FromDateTime(new DateTime(2026, 3, 14, 9, 26, 52));
    Assert.IsTrue(dosA == dosB && dosA != dosC);
    Assert.IsTrue(dosA.ToString().Contains("2025"));
    Assert.Throws<ArgumentOutOfRangeException>(() => DosDateTime.FromDateTime(new DateTime(2108, 1, 1)));
    Assert.IsFalse(new DosDateTime(0, 0x2001).TryToDateTime(out _)); // month=0
    Assert.IsFalse(new DosDateTime(0, 0x01A0).TryToDateTime(out _)); // day=0 or > daysInMonth
    Assert.IsFalse(new DosDateTime(0xC000, 0x0021).TryToDateTime(out _)); // hour=24
    Assert.IsFalse(new DosDateTime(0x07E0, 0x0021).TryToDateTime(out _)); // min=63
    Assert.IsFalse(new DosDateTime(0x001E, 0x0021).TryToDateTime(out _)); // sec=60

    var u32a = UnixTimestamp32.FromDateTime(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
    var u32b = new UnixTimestamp32(u32a.Seconds);
    Assert.IsTrue(u32a == u32b && u32a.Equals((object) u32b) && !u32a.Equals(null));
    Assert.AreEqual(u32a.GetHashCode(), u32b.GetHashCode());
    Assert.Throws<ArgumentOutOfRangeException>(() => UnixTimestamp32.FromDateTimeOffset(DateTimeOffset.FromUnixTimeSeconds(-1)));
    Assert.Throws<ArgumentOutOfRangeException>(() => UnixTimestamp32.FromDateTimeOffset(DateTimeOffset.FromUnixTimeSeconds((long) uint.MaxValue + 1)));

    Assert.IsTrue(new Rgb565(1, 2, 3) == new Rgb565(1, 2, 3) && new Rgb565(1, 2, 3) != new Rgb565(1, 2, 4));
    Assert.IsTrue(new Rgb565(1, 2, 3).Equals((object) new Rgb565(1, 2, 3)) && !new Rgb565(1, 2, 3).Equals(null));
    Assert.AreEqual(new Rgb565(1, 2, 3).GetHashCode(), new Rgb565(1, 2, 3).GetHashCode());

    Assert.IsTrue(new Rgba5551(1, 2, 3, 1) == new Rgba5551(1, 2, 3, 1) && new Rgba5551(1, 2, 3, 1) != new Rgba5551(1, 2, 3, 0));
    Assert.IsTrue(new Rgba5551(1, 2, 3, 1).Equals((object) new Rgba5551(1, 2, 3, 1)));
    Assert.AreEqual(new Rgba5551(1, 2, 3, 1).GetHashCode(), new Rgba5551(1, 2, 3, 1).GetHashCode());

    Assert.IsTrue(new Rgba4444(1, 2, 3, 4) == new Rgba4444(1, 2, 3, 4) && new Rgba4444(1, 2, 3, 4) != new Rgba4444(1, 2, 3, 5));
    Assert.IsTrue(new Rgba4444(1, 2, 3, 4).Equals((object) new Rgba4444(1, 2, 3, 4)));
    Assert.AreEqual(new Rgba4444(1, 2, 3, 4).GetHashCode(), new Rgba4444(1, 2, 3, 4).GetHashCode());

    Assert.IsTrue(new Rgba1010102(1, 2, 3, 1) == new Rgba1010102(1, 2, 3, 1) && new Rgba1010102(1, 2, 3, 1) != new Rgba1010102(1, 2, 3, 2));
    Assert.IsTrue(new Rgba1010102(1, 2, 3, 1).Equals((object) new Rgba1010102(1, 2, 3, 1)));
    Assert.AreEqual(new Rgba1010102(1, 2, 3, 1).GetHashCode(), new Rgba1010102(1, 2, 3, 1).GetHashCode());

    Assert.IsTrue(new Rgb24(1, 2, 3).Equals((object) new Rgb24(1, 2, 3)) && new Rgb24(1, 2, 3) != new Rgb24(1, 2, 4));
    Assert.IsTrue(new Bgra32(1, 2, 3, 4).Equals((object) new Bgra32(1, 2, 3, 4)) && new Bgra32(1, 2, 3, 4) != new Bgra32(1, 2, 3, 5));
    Assert.IsTrue(new Argb32(1, 2, 3, 4).Equals((object) new Argb32(1, 2, 3, 4)) && new Argb32(1, 2, 3, 4) != new Argb32(1, 2, 3, 5));

    var m33 = new Matrix3x3(1, 2, 3, 4, 5, 6, 7, 8, 9);
    Assert.IsTrue(m33.Equals((object) new Matrix3x3(1, 2, 3, 4, 5, 6, 7, 8, 9)) && m33 == new Matrix3x3(1, 2, 3, 4, 5, 6, 7, 8, 9) && m33 != new Matrix3x3());
    var m34 = new Matrix3x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12);
    Assert.IsTrue(m34.Equals((object) new Matrix3x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12)) && m34 == new Matrix3x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12) && m34 != new Matrix3x4());

    // Reversed string tag helpers & zero unpack
    Assert.AreEqual("", SchemaBinaryTagHelper.UnpackAsciiTag32(0));
    Assert.AreEqual("", SchemaBinaryTagHelper.UnpackAsciiTag64(0));
    using var tagBw = new SchemaBinaryWriter(Endianness.LittleEndian);
    SchemaBinaryTagHelper.WriteReversedString(tagBw, "TEXR", 4);
    SchemaBinaryTagHelper.WriteReversedString(tagBw, "LONGERTAG1", 10);
    var tagBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(tagBw);
    using var tagBr = new SchemaBinaryReader(tagBytes, Endianness.LittleEndian);
    Assert.AreEqual("TEXR", SchemaBinaryTagHelper.ReadReversedString(tagBr, 4));
    Assert.AreEqual("LONGERTAG1", SchemaBinaryTagHelper.ReadReversedString(tagBr, 10));
  }
}

