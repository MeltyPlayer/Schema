using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;

namespace schema.binary.build;

internal partial class TupleBuildTests {
  public enum ColorTag : ushort {
    Red = 1,
    Green = 2,
    Blue = 3,
  }

  [BinarySchema]
  public partial struct InnerPair : IBinaryConvertible {
    public byte Kind { get; set; }
    public ushort Value { get; set; }
  }

  [BinarySchema]
  public sealed partial class SubNode : IBinaryConvertible {
    public int Id { get; set; }
    public float Weight { get; set; }
  }

  [BinarySchema]
  public sealed partial record RecordWithTuples(
      (int Count, uint Offset) Primary,
      (ushort Tag, Vector2 Pos) Meta) : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class RichAoSTupleContainer : IBinaryConvertible {
    public (int Count, uint Offset) NamedPair { get; set; }
    public (ColorTag, ushort) UnnamedPair { get; set; }
    public (int @type, ushort @ref) KeywordPair { get; set; }
    public ((byte tag, byte flags) head, InnerPair sub, SubNode node) Nested { get; set; } = (default, default, new SubNode());
    public (int a0, byte a1, ushort a2, uint a3, float a4, sbyte a5, short a6, ulong a7) EightTuple { get; set; }

    [WHasValue(nameof(OptionalTuple))]
    [IntegerFormat(IntegerType.Byte)]
    public bool HasOptional { get; private set; }

    [RIf(nameof(HasOptional))]
    public (int X, int Y)? OptionalTuple { get; set; }

    public (ushort A, uint B) ReadOnlyExpected { get; } = (0x1234, 0x56789ABC);

    [WElementCountOf(nameof(ArrayItems))]
    public byte ArrayCount { get; private set; }

    [RElementCount(nameof(ArrayCount))]
    public (int Count, uint Offset)[] ArrayItems { get; set; } = [];

    [ElementCount(2)]
    public List<(byte A, Vector2 P)> ListItems { get; set; } = [];

    [ElementCount(2)]
    public ImmutableArray<(ushort X, ushort Y)> ImmutableItems { get; set; } = ImmutableArray<(ushort, ushort)>.Empty;

    [ElementCount(2)]
    public Memory<(int A, int B)> MemoryItems { get; set; } = Memory<(int, int)>.Empty;

    public (byte R, byte G)[,] Grid { get; } = new (byte, byte)[2, 2];

    [WElementCountOf(nameof(PointerItems))]
    public byte PtrCount { get; private set; }

    [PointersToElements(IntegerType.UInt32)]
    [RElementCount(nameof(PtrCount))]
    public (ushort A, uint B)[] PointerItems { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class UntilEofTupleContainer : IBinaryConvertible {
    [RUntilEof]
    public (int Count, uint Offset)[] Entries { get; set; } = [];
  }

  [BinarySchema]
  public partial struct SpanTupleChild : IBinaryConvertible {
    public (byte Kind, ushort Id) Header { get; set; }
    public (int @type, Vector2 Pos) Meta { get; set; }
  }

  [BinarySchema]
  public sealed partial class SpanTupleContainer : IBinaryConvertible {
    public (int Count, uint Offset) NamedPair { get; set; }
    public (ColorTag, ushort) UnnamedPair { get; set; }
    public (int @type, ushort @ref) KeywordPair { get; set; }
    public ((byte tag, byte flags) head, InnerPair sub, SubNode node) Nested { get; set; } = (default, default, new SubNode());
    public (int a0, byte a1, ushort a2, uint a3, float a4, sbyte a5, short a6, ulong a7) EightTuple { get; set; }
    public SpanTupleChild Child { get; set; }

    [WHasValue(nameof(OptionalTuple))]
    [IntegerFormat(IntegerType.Byte)]
    public bool HasOptional { get; private set; }

    [RIf(nameof(HasOptional))]
    public (int X, int Y)? OptionalTuple { get; set; }

    [WElementCountOf(nameof(ArrayItems))]
    public byte ArrayCount { get; private set; }

    [RElementCount(nameof(ArrayCount))]
    public (int Count, uint Offset)[] ArrayItems { get; set; } = [];

    [ElementCount(2)]
    public List<(byte A, Vector2 P)> ListItems { get; set; } = [];

    [ElementCount(2)]
    public ImmutableArray<(ushort X, ushort Y)> ImmutableItems { get; set; } = ImmutableArray<(ushort, ushort)>.Empty;

    [ElementCount(2)]
    public Memory<(int A, int B)> MemoryItems { get; set; } = Memory<(int, int)>.Empty;
  }

  [Test]
  public async Task TestRichAoSTupleRoundTrip() {
    var src = new RichAoSTupleContainer {
        NamedPair = (42, 0x10203040),
        UnnamedPair = (ColorTag.Blue, 99),
        KeywordPair = (7, 8),
        Nested = ((0xAB, 0xCD), new InnerPair { Kind = 5, Value = 0x777 }, new SubNode { Id = 11, Weight = 2.5f }),
        EightTuple = (-1, 2, 300, 4000, 1.5f, -9, -200, 9876543210UL),
        OptionalTuple = (10, -20),
        ArrayItems = [(1, 100u), (2, 200u), (3, 300u)],
        ListItems = [(10, new Vector2(1.5f, -2.5f)), (20, new Vector2(3.5f, 4.5f))],
        ImmutableItems = ImmutableArray.Create(((ushort) 11, (ushort) 22), ((ushort) 33, (ushort) 44)),
        MemoryItems = new[] { (-5, 5), (-6, 6) },
        PointerItems = [(0x1111, 0x22223333u), (0x4444, 0x55556666u)],
    };
    src.Grid[0, 0] = (1, 2);
    src.Grid[0, 1] = (3, 4);
    src.Grid[1, 0] = (5, 6);
    src.Grid[1, 1] = (7, 8);

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<RichAoSTupleContainer>();

    Assert.AreEqual(src.NamedPair, dst.NamedPair);
    Assert.AreEqual(src.UnnamedPair, dst.UnnamedPair);
    Assert.AreEqual(src.KeywordPair, dst.KeywordPair);
    Assert.AreEqual(src.Nested.head, dst.Nested.head);
    Assert.AreEqual(src.Nested.sub, dst.Nested.sub);
    Assert.AreEqual(src.Nested.node.Id, dst.Nested.node.Id);
    Assert.AreEqual(src.Nested.node.Weight, dst.Nested.node.Weight);
    Assert.AreEqual(src.EightTuple, dst.EightTuple);
    Assert.AreEqual(src.OptionalTuple, dst.OptionalTuple);
    CollectionAssert.AreEqual(src.ArrayItems, dst.ArrayItems);
    CollectionAssert.AreEqual(src.ListItems, dst.ListItems);
    CollectionAssert.AreEqual(src.ImmutableItems, dst.ImmutableItems);
    CollectionAssert.AreEqual(src.MemoryItems.ToArray(), dst.MemoryItems.ToArray());
    Assert.AreEqual(src.Grid[1, 1], dst.Grid[1, 1]);
    CollectionAssert.AreEqual(src.PointerItems, dst.PointerItems);
  }

  [Test]
  public async Task TestRecordAndUntilEofTupleRoundTrip() {
    var recSrc = new RecordWithTuples((123, 456u), (78, new Vector2(9f, 10f)));
    var recBw = new SchemaBinaryWriter();
    recSrc.Write(recBw);
    var recBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(recBw);
    using var recBr = new SchemaBinaryReader(new MemoryStream(recBytes));
    var recDst = RecordWithTuples.ReadNew(recBr);
    Assert.AreEqual(recSrc, recDst);

    var eofSrc = new UntilEofTupleContainer {
        Entries = [(1, 10u), (2, 20u), (3, 30u), (4, 40u)],
    };
    var eofBw = new SchemaBinaryWriter();
    eofSrc.Write(eofBw);
    var eofBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(eofBw);
    using var eofBr = new SchemaBinaryReader(new MemoryStream(eofBytes));
    var eofDst = eofBr.ReadNew<UntilEofTupleContainer>();
    CollectionAssert.AreEqual(eofSrc.Entries, eofDst.Entries);
  }

  [Test]
  public async Task TestSpanFastPathTupleRoundTripAndContiguousBytes() {
    var src = new SpanTupleContainer {
        NamedPair = (42, 0x10203040),
        UnnamedPair = (ColorTag.Green, 99),
        KeywordPair = (-7, 8),
        Nested = ((0xAB, 0xCD), new InnerPair { Kind = 5, Value = 0x777 }, new SubNode { Id = 11, Weight = 2.5f }),
        EightTuple = (-1, 2, 300, 4000, 1.5f, -9, -200, 9876543210UL),
        Child = new SpanTupleChild {
            Header = (9, 0x4567),
            Meta = (17, new Vector2(1.25f, -3.5f)),
        },
        OptionalTuple = (10, -20),
        ArrayItems = [(1, 100u), (2, 200u), (3, 300u)],
        ListItems = [(10, new Vector2(1.5f, -2.5f)), (20, new Vector2(3.5f, 4.5f))],
        ImmutableItems = ImmutableArray.Create(((ushort) 11, (ushort) 22), ((ushort) 33, (ushort) 44)),
        MemoryItems = new[] { (-5, 5), (-6, 6) },
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var slowBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

#if NET8_0_OR_GREATER
    var spanBytes = SchemaSerializer.ToArray(src, Endianness.LittleEndian);
    CollectionAssert.AreEqual(slowBytes, spanBytes);

    var dst = SchemaSerializer.Deserialize<SpanTupleContainer>(spanBytes, Endianness.LittleEndian);
#else
    using var contiguousBr = new SchemaBinaryReader(slowBytes, Endianness.LittleEndian);
    var dst = contiguousBr.ReadNew<SpanTupleContainer>();
#endif

    Assert.AreEqual(src.NamedPair, dst.NamedPair);
    Assert.AreEqual(src.UnnamedPair, dst.UnnamedPair);
    Assert.AreEqual(src.KeywordPair, dst.KeywordPair);
    Assert.AreEqual(src.Nested.head, dst.Nested.head);
    Assert.AreEqual(src.Nested.sub, dst.Nested.sub);
    Assert.AreEqual(src.Nested.node.Id, dst.Nested.node.Id);
    Assert.AreEqual(src.Nested.node.Weight, dst.Nested.node.Weight);
    Assert.AreEqual(src.EightTuple, dst.EightTuple);
    Assert.AreEqual(src.Child.Header, dst.Child.Header);
    Assert.AreEqual(src.Child.Meta, dst.Child.Meta);
    Assert.AreEqual(src.OptionalTuple, dst.OptionalTuple);
    CollectionAssert.AreEqual(src.ArrayItems, dst.ArrayItems);
    CollectionAssert.AreEqual(src.ListItems, dst.ListItems);
    CollectionAssert.AreEqual(src.ImmutableItems, dst.ImmutableItems);
    CollectionAssert.AreEqual(src.MemoryItems.ToArray(), dst.MemoryItems.ToArray());

    // Also verify contiguous SchemaBinaryReader(byte[]) fast path + truncated span failure.
    using var br = new SchemaBinaryReader(slowBytes, Endianness.LittleEndian);
    var brDst = br.ReadNew<SpanTupleContainer>();
    Assert.AreEqual(src.NamedPair, brDst.NamedPair);
    Assert.AreEqual(src.Child.Meta, brDst.Child.Meta);

    var truncatedReader = new SchemaSpanReader(slowBytes.AsSpan(0, slowBytes.Length - 1), Endianness.LittleEndian);
    Assert.IsFalse(new SpanTupleContainer().TryReadFast(ref truncatedReader));

    // Also test null OptionalTuple & RecordWithTuples in BigEndian via Span fast path.
    src.OptionalTuple = null;
    var nullBw = new SchemaBinaryWriter(Endianness.BigEndian);
    src.Write(nullBw);
    var nullBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(nullBw);
#if NET8_0_OR_GREATER
    var nullSpanBytes = SchemaSerializer.ToArray(src, Endianness.BigEndian);
    CollectionAssert.AreEqual(nullBytes, nullSpanBytes);
    var nullDst = SchemaSerializer.Deserialize<SpanTupleContainer>(nullSpanBytes, Endianness.BigEndian);
#else
    using var nullBr = new SchemaBinaryReader(nullBytes, Endianness.BigEndian);
    var nullDst = nullBr.ReadNew<SpanTupleContainer>();
#endif
    Assert.IsNull(nullDst.OptionalTuple);
    CollectionAssert.AreEqual(src.ArrayItems, nullDst.ArrayItems);

    var recSrc = new RecordWithTuples((321, 654u), (98, new Vector2(-1f, 2.5f)));
    Assert.AreEqual(18, ((ISchemaSpanFastWritable) recSrc).FastStaticByteSize);
#if NET8_0_OR_GREATER
    var recBytes = SchemaSerializer.ToArray(recSrc, Endianness.BigEndian);
    var recSpanReader = new SchemaSpanReader(recBytes, Endianness.BigEndian);
    Assert.IsTrue(RecordWithTuples.TryReadFast(ref recSpanReader, out var recDst));
    Assert.AreEqual(recSrc, recDst);
#endif
  }
}

