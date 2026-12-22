#if NET8_0_OR_GREATER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;
using schema.testing;
using schema.util.asserts;
using schema.util.enumerables;
using schema.util.streams;


namespace schema.binary;

internal sealed class SchemaAbstractionsCoverageTests {
  private sealed class SampleStaticDeserializable(int value)
      : IBinaryDeserializable<SampleStaticDeserializable> {
    public int Value { get; } = value;

    public void Read(IBinaryReader br) { }

    public static SampleStaticDeserializable ReadNew(IBinaryReader br)
      => new(br.ReadInt32());
  }

  private sealed class SampleStaticConvertible(int value)
      : IBinaryConvertible, IBinaryConvertible<SampleStaticConvertible> {
    public SampleStaticConvertible() : this(0) { }
    public int Value { get; set; } = value;

    public void Read(IBinaryReader br) => this.Value = br.ReadInt32();

    public static SampleStaticConvertible ReadNew(IBinaryReader br)
      => new(br.ReadInt32());

    public void Write(IBinaryWriter bw) => bw.WriteInt32(this.Value);
  }

  [Test]
  public void TestAttributesConstructorsAndProperties() {
    var iecType = new InnerElementCountAttribute(typeof(ushort));
    Assert.AreEqual(IntegerType.UInt16, iecType.LengthType);
    Assert.AreEqual(SequenceCountType.ImmediateValue, iecType.Method);

    var iecConst = new InnerElementCountAttribute(5u);
    Assert.AreEqual(5u, iecConst.ConstLength);

    var iecOther = new InnerElementCountAttribute("Count");
    Assert.AreEqual("Count", iecOther.OtherMemberName);

    var iecGeneric = new InnerElementCountAttribute<uint>();
    Assert.AreEqual(IntegerType.UInt32, iecGeneric.LengthType);

    var irec = new InnerRElementCountAttribute("ReadCount");
    Assert.AreEqual("ReadCount", irec.OtherMemberName);

    var irbc = new InnerRSequenceByteCountAttribute("ByteLen");
    Assert.AreEqual("ByteLen", irbc.OtherMemberName);

    var ius = new InnerUntilSentinelAttribute((byte) 0xFF) { IncludeTerminator = true };
    Assert.AreEqual((byte) 0xFF, ius.SentinelValue);
    Assert.IsTrue(ius.IncludeTerminator);

    Assert.IsNotNull(new InnerRUntilEofAttribute());

    var iccType = new InnerCharCountAttribute(typeof(byte));
    Assert.AreEqual(IntegerType.Byte, iccType.LengthType);
    var iccConst = new InnerCharCountAttribute(4u);
    Assert.AreEqual(4u, iccConst.ConstLength);
    var iccGeneric = new InnerCharCountAttribute<ushort>();
    Assert.AreEqual(IntegerType.UInt16, iccGeneric.LengthType);

    Assert.IsNotNull(new InnerNullTerminatedAttribute());
    var itb = new InnerTerminatedByAttribute('\n');
    Assert.AreEqual('\n', itb.Terminator);

    var vr1 = new ValidateRangeAttribute(1UL, 10UL);
    var vr2 = new ValidateRangeAttribute(0.5, 2.5);
    var vr3 = new ValidateRangeAttribute((object) (byte) 1, (object) (byte) 9);
    Assert.AreEqual(1UL, vr1.Min);
    Assert.AreEqual(2.5, vr2.Max);
    Assert.AreEqual((byte) 9, vr3.Max);

    var chunksChar = new ChunksAttribute(tagCharCount: 4, sizeType: IntegerType.UInt16);
    Assert.AreEqual(4u, chunksChar.TagCharCount);
    Assert.AreEqual(typeof(string), chunksChar.TagType);
    Assert.IsNull(chunksChar.EndTag);
    var chunksGeneric = new ChunksAttribute<uint, object>(IntegerType.Int32);
    Assert.AreEqual(typeof(object), chunksGeneric.ValueType);
    Assert.AreEqual(IntegerType.UInt32, chunksGeneric.TagIntegerType);

    var bfType = new BitFieldSchemaAttribute(typeof(ushort), BitOrder.MsbFirst);
    Assert.AreEqual(IntegerType.UInt16, bfType.BackingType);
    var bfGen = new BitFieldSchemaAttribute<uint>(BitOrder.LsbFirst);
    Assert.AreEqual(IntegerType.UInt32, bfGen.BackingType);

    var rpeNull = new RPointersToElementsOrNullAttribute(typeof(int), -1);
    Assert.AreEqual(IntegerType.Int32, rpeNull.PointerType);
    Assert.AreEqual(-1L, rpeNull.NullValue);
    Assert.IsNull(new RPointersToElementsOrNullAttribute<uint>(-2).Base);

    var peNull = new PointersToElementsOrNullAttribute(typeof(uint), 0);
    Assert.AreEqual(IntegerType.UInt32, peNull.PointerType);
    Assert.AreEqual(0L, new PointersToElementsOrNullAttribute<int>().NullValue);

    var rpe = new RPointersToElementsAttribute(typeof(ushort));
    Assert.AreEqual(IntegerType.UInt16, rpe.PointerType);
    Assert.AreEqual(IntegerType.Byte, new RPointersToElementsAttribute<byte>().PointerType);

    var pe = new PointersToElementsAttribute(typeof(ushort));
    Assert.AreEqual(IntegerType.UInt16, pe.PointerType);
    Assert.AreEqual(IntegerType.Byte, new PointersToElementsAttribute<byte>().PointerType);

    var scoped = new ScopedSizeAttribute(typeof(ushort), includedHeaderBytes: 4);
    Assert.AreEqual(IntegerType.UInt16, scoped.SizeType);
    Assert.AreEqual(IntegerType.UInt32, new ScopedSizeAttribute<uint>(2).SizeType);

    var sbc = new StringByteCountAttribute(typeof(byte));
    Assert.AreEqual(IntegerType.Byte, sbc.ImmediateLengthType);
    Assert.AreEqual(IntegerType.UInt16, new StringByteCountAttribute<ushort>().ImmediateLengthType);

    var cc = new CharCountAttribute(typeof(byte));
    Assert.AreEqual(IntegerType.Byte, cc.ImmediateLengthType);
    Assert.AreEqual(IntegerType.UInt16, new CharCountAttribute<ushort>().ImmediateLengthType);

    var ifAttr = new IfAttribute(typeof(byte));
    Assert.AreEqual(IfSourceType.ImmediateValue, ifAttr.SourceType);
    Assert.AreEqual(IntegerType.Byte, ifAttr.ImmediateBooleanType);
    Assert.AreEqual(IntegerType.UInt16, new IfAttribute<ushort>().ImmediateBooleanType);

    var sqbc = new SequenceByteCountAttribute(typeof(ushort));
    Assert.AreEqual(IntegerType.UInt16, sqbc.LengthType);
    Assert.AreEqual(IntegerType.UInt32, new SequenceByteCountAttribute<uint>().LengthType);

    var sc = new SwitchCaseAttribute(1, typeof(int));
    Assert.AreEqual(1, sc.TagValue);
    Assert.AreEqual(typeof(int), sc.TargetType);

    var sd = new SwitchDefaultAttribute(typeof(string));
    Assert.AreEqual(typeof(string), sd.TargetType);

    var eae = new ElementAlignEndAttribute("AlignMember");
    Assert.AreEqual(AlignSourceType.OtherMember, eae.Method);
    Assert.AreEqual("AlignMember", eae.OtherMemberName);
  }

  [Test]
  public void TestWriterHandlesIntegerTypesAssertsEnumerablesAndChunkLists() {
    var l1 = new WriterLabel(1);
    var l2 = new WriterLabel(1);
    var l3 = new WriterLabel(-5);
    Assert.IsTrue(l1.IsValid && !l3.IsValid && !WriterLabel.Invalid.IsValid);
    Assert.IsTrue(l1 == l2 && l1 != l3 && l1.Equals((object) l2) && !l1.Equals("x"));
    Assert.AreEqual(l1.GetHashCode(), l2.GetHashCode());

    var p1 = new WriterPatch(2);
    var p2 = new WriterPatch(2);
    Assert.IsTrue(p1 == p2 && p1 != WriterPatch.Invalid && p1.Equals((object) p2) && !p1.Equals(null));
    Assert.AreEqual(p1.GetHashCode(), p2.GetHashCode());

    var h1 = new SharedWriteHandle(3);
    var h2 = new SharedWriteHandle(3);
    Assert.IsTrue(h1 == h2 && h1 != SharedWriteHandle.Invalid && h1.Equals((object) h2) && !h1.Equals(null));
    Assert.AreEqual(h1.GetHashCode(), h2.GetHashCode());

    foreach (IntegerType t in Enum.GetValues<IntegerType>()) {
      _ = t.AsNumberType();
      _ = t.AsPrimitiveType();
      _ = t.CanAcceptAnInt32();
      _ = t.CanBeStoredInAnInt32();
    }
    Assert.Throws<ArgumentOutOfRangeException>(() => ((IntegerType) 999).AsNumberType());

    Asserts.Null(null);
    Asserts.Same("abc", "abc");
    Asserts.Equal<int>([1, 2], [1, 2]);
    Asserts.Equal((IEnumerable) new[] { 1, 2 }, (IEnumerable) new[] { 1, 2 });
    Assert.Throws<Asserts.AssertionException>(() => Asserts.Equal<int>([1, 2], [1, 3]));
    Assert.Throws<Asserts.AssertionException>(() => Asserts.Equal((IEnumerable) new[] { 1 }, (IEnumerable) new[] { 2 }));
    Assert.Throws<Asserts.AssertionException>(() => Asserts.Equal<int>(new[] { 1, 2 }.AsSpan(), new[] { 1, 3 }.AsSpan()));
    Assert.IsTrue(Asserts.AllEqual<int>(ReadOnlySpan<int>.Empty));
    Assert.Throws<Asserts.AssertionException>(() => Asserts.AllEqual(1, 2));
    Assert.AreEqual("hi", Asserts.AsA<string>("hi"));
    Assert.Throws<Asserts.AssertionException>(() => Asserts.AsA<int>("hi"));
    var failEx = Assert.Throws<Asserts.AssertionException>(() => Asserts.Fail("boom"))!;
    Assert.IsNotNull(failEx.StackTrace);

    var filtered = EnumerableExtensions.WhereNonnull<string>(["a", null, "b"]).ToArray();
    CollectionAssert.AreEqual(new[] { "a", "b" }, filtered);

    var list = new SchemaChunkList<string, object>();
    var view = ChunkFilteredList<string, object, string>.ForTag(list, "TAG1");
    list.AddWithVersion(new ChunkEntry<string, object>("TAG1", "one"));
    list.AddWithVersion(new ChunkEntry<string, object>("TAG2", "two"));
    using (var genEnum = ((IEnumerable<string>) view).GetEnumerator()) {
      Assert.IsTrue(genEnum.MoveNext());
      Assert.AreEqual("one", genEnum.Current);
      genEnum.Reset();
      Assert.IsTrue(genEnum.MoveNext());
      Assert.IsFalse(genEnum.MoveNext());
    }
    var objEnum = ((IEnumerable) view).GetEnumerator();
    Assert.IsTrue(objEnum.MoveNext());
    list.AddWithVersion(new ChunkEntry<string, object>("TAG1", "three"));
    Assert.Throws<InvalidOperationException>(() => objEnum.MoveNext());
    Assert.Throws<InvalidOperationException>(() => objEnum.Reset());

    var entryList = list.AsObjectList();
    var entryEnum = ((IEnumerable) entryList).GetEnumerator();
    Assert.IsTrue(entryEnum.MoveNext());
    Assert.AreEqual("TAG1", ((ChunkEntry<object, object>) entryEnum.Current!).Tag);
    entryEnum.Reset();
    Assert.IsTrue(entryEnum.MoveNext());
    list.AddWithVersion(new ChunkEntry<string, object>("TAG3", "four"));
    Assert.Throws<InvalidOperationException>(() => entryEnum.Reset());

    using var br = new SchemaBinaryReader(BitConverter.GetBytes(42).Concat(BitConverter.GetBytes(7)).ToArray());
    var one = br.ReadNewStatic<SampleStaticDeserializable>();
    Assert.AreEqual(42, one.Value);
    var many = new SampleStaticDeserializable[1];
    br.ReadNewsStatic(many);
    Assert.AreEqual(7, many[0].Value);
  }

  [Test]
  public async System.Threading.Tasks.Task TestSchemaTestingAssertAndMemoryStreamsCoverage() {
    var s1 = new SampleStaticConvertible(11);
    var s2 = new SampleStaticConvertible(22);
    await BinarySchemaAssert.WritesAllAndReadsIdentically(Endianness.LittleEndian, s1, s2);
    await BinarySchemaAssert.WritesAllAndReadsIdentically(Endianness.LittleEndian, false, s1, s2);

    using var sr = new SchemaBinaryReader(BitConverter.GetBytes(99));
    await BinarySchemaAssert.ReadsAndWritesIdenticallyNew<SampleStaticConvertible>(sr, true);
    await BinarySchemaAssert.WritesAndReadsIdentically(s1, Endianness.BigEndian, false);

    using var sms = SchemaMemoryStream.From(new byte[] { 10, 20, 30, 40 });
    Assert.AreEqual(10, sms.ReadByte());
    var buf = new byte[2];
    sms.ReadIntoBuffer(buf);
    CollectionAssert.AreEqual(new byte[] { 20, 30 }, buf);
    Assert.AreEqual(1, sms.TryToReadIntoBuffer(buf));

    using var wsms = new SchemaMemoryStream(new System.IO.MemoryStream());
    wsms.WriteByte(0xAB);
    wsms.Write(new byte[] { 0xCD, 0xEF });
    wsms.Position = 0;
    Assert.AreEqual(0xAB, wsms.ReadByte());

    using var cms = new ChunkedMemoryStream([1, 2, 3, 4], maxRead: 2, seekable: true);
    Assert.AreEqual(4, cms.Length);
    cms.Seek(1, System.IO.SeekOrigin.Begin);
    Assert.AreEqual(2, cms.ReadByte());
    cms.Seek(-1, System.IO.SeekOrigin.End);
    Assert.AreEqual(4, cms.ReadByte());
    Assert.Throws<System.IO.IOException>(() => cms.Seek(-5, System.IO.SeekOrigin.Begin));
    Assert.Throws<NotSupportedException>(() => cms.SetLength(2));
    Assert.Throws<NotSupportedException>(() => cms.WriteByte(1));
    cms.Dispose();
    Assert.IsTrue(cms.Disposed);

    Span<byte> spanBuf = stackalloc byte[16];
    var sw = new SchemaSpanWriter(spanBuf, Endianness.LittleEndian);
    sw.SetEndianness(Endianness.BigEndian);
    sw.WriteKnownFloatStruct(new System.Numerics.Vector2(1.5f, -2.5f));
    sw.SetEndianness(Endianness.LittleEndian);
    sw.WriteUInt32(0x11223344u);

    var spanReader = new SchemaSpanReader(spanBuf, Endianness.LittleEndian);
    spanReader.SetEndianness(Endianness.BigEndian);
    Assert.IsTrue(spanReader.TryReadVector2(out var v2, true));
    Assert.AreEqual(new System.Numerics.Vector2(1.5f, -2.5f), v2);
    spanReader.SetEndianness(Endianness.LittleEndian);
    Assert.IsTrue(spanReader.TryReadUInt32(out var u32));
    Assert.AreEqual(0x11223344u, u32);
  }
}
#endif
