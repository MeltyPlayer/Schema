using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build.align;

public partial class FixedSizeAndSkipToPositionBuildTests {
  [BinarySchema]
  [FixedSize(16, FillByte = 0xAA)]
  public partial struct FixedSpanEntry : IBinaryConvertible<FixedSpanEntry> {
    public byte Kind { get; set; }

    [SkipToPosition(8, FillByte = 0x55)]
    public uint Id { get; set; }

    public ushort Flags { get; set; }
  }

  [BinarySchema]
  public partial class ParentWithFixedChild : IBinaryConvertible {
    public uint MagicTag { get; set; }
    public byte AlignmentSkew { get; set; }
    public FixedSpanEntry Entry { get; set; }
    public ushort Trailer { get; set; }
  }

  [BinarySchema]
  [FixedSize(32, FillByte = 0xCC)]
  public partial class DynamicHeaderFixedSize : IBinaryConvertible {
    [NullTerminated]
    public string Name { get; set; } = "";

    [SkipToPosition(16, FillByte = 0xEE)]
    public uint Version { get; set; }

    public ushort Count { get; set; }
  }

  [Test]
  public async Task TestFixedSizeSpanStructAndNonZeroParentOffsetRoundTrip() {
    Assert.AreEqual(16, FixedSpanEntry.SCHEMA_SIZE);
    Assert.IsTrue(typeof(ISchemaSpanFastWritable).IsAssignableFrom(typeof(FixedSpanEntry)));

    var model = new ParentWithFixedChild {
        MagicTag = 0x12345678,
        AlignmentSkew = 0x99,
        Entry = new FixedSpanEntry {
            Kind = 0x42,
            Id = 0xDEADBEEF,
            Flags = 0x1337,
        },
        Trailer = 0xABCD,
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // 4 (MagicTag) + 1 (AlignmentSkew) + 16 (FixedSpanEntry) + 2 (Trailer) = 23 bytes
    Assert.AreEqual(23, bytes.Length);
    // Verify custom fill bytes at entry offsets: [5..21]
    Assert.AreEqual(0x42, bytes[5]);
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0x55, 7), bytes[6..13]);
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0xAA, 2), bytes[19..21]);

    await BinarySchemaAssert.WritesAndReadsIdentically(model);

    // Verify Span serializer fast path and round-trip matches stream serializer
    Assert.IsTrue(typeof(ISchemaSpanFastWritable).IsAssignableFrom(typeof(ParentWithFixedChild)));
    Assert.IsTrue(typeof(ISchemaSpanFastMutableReadable).IsAssignableFrom(typeof(ParentWithFixedChild)));
    var spanBytes = SchemaSerializer.ToArray(model);
    CollectionAssert.AreEqual(bytes, spanBytes);
    var fromSpan = SchemaSerializer.Deserialize<ParentWithFixedChild>(spanBytes);
    Assert.AreEqual(model.Entry.Kind, fromSpan.Entry.Kind);
    Assert.AreEqual(model.Entry.Id, fromSpan.Entry.Id);
    Assert.AreEqual(model.Entry.Flags, fromSpan.Entry.Flags);
    Assert.AreEqual(model.Trailer, fromSpan.Trailer);

    Assert.IsTrue(SchemaSerializer.TryDeserializeFast<FixedSpanEntry>(bytes.AsSpan(5, 16), out var fastEntry));
    Assert.AreEqual(model.Entry.Kind, fastEntry.Kind);
    Assert.AreEqual(model.Entry.Id, fastEntry.Id);
    Assert.AreEqual(model.Entry.Flags, fastEntry.Flags);
  }

  [Test]
  public async Task TestDynamicPrecedingStringFixedSizeAndSkipToPositionRoundTrip() {
    Assert.AreEqual(32, DynamicHeaderFixedSize.SCHEMA_SIZE);
    Assert.IsFalse(typeof(ISchemaSpanFastWritable).IsAssignableFrom(typeof(DynamicHeaderFixedSize)));

    var model = new DynamicHeaderFixedSize {
        Name = "hello",
        Version = 7,
        Count = 42,
    };

    var bw = new SchemaBinaryWriter();
    model.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    Assert.AreEqual(32, bytes.Length);
    // "hello\0" is 6 bytes -> bytes [6..16] filled with 0xEE
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0xEE, 10), bytes[6..16]);
    // Version(4) + Count(2) = 6 bytes at [16..22] -> [22..32] filled with 0xCC
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0xCC, 10), bytes[22..32]);

    await BinarySchemaAssert.WritesAndReadsIdentically(model);
  }

  [Test]
  public void TestRuntimeOverflowThrows() {
    var model = new DynamicHeaderFixedSize {
        Name = "this string is way longer than 16 bytes!",
        Version = 1,
        Count = 2,
    };

    var bw = new SchemaBinaryWriter();
    Assert.Catch<Exception>(() => model.Write(bw));

    var raw = new byte[64];
    System.Text.Encoding.ASCII.GetBytes(model.Name).CopyTo(raw, 0);
    using var br = new SchemaBinaryReader(new MemoryStream(raw));
    Assert.Catch<Exception>(() => br.ReadNew<DynamicHeaderFixedSize>());
  }

  [BinarySchema]
  [FixedSize(nameof(TotalSize), FillByte = 0xAA)]
  public partial class DynamicSizeContainer : IBinaryConvertible {
    public uint TotalSize { get; set; }
    public ushort Value { get; set; }
  }

  [BinarySchema]
  public partial record ReadNewDynamicFixedRecord(
      uint FrameSize,
      [property: FixedSize("FrameSize", FillByte = 0xEE, AlignEnd = 0x20)]
      ushort Value) : IBinaryDeserializable;

  [Test]
  public void TestReadNewDynamicMemberFixedSizeWithAlignEnd() {
    // FrameSize(4) + Value(2) + 8 pad bytes (FrameSize=10 starting at offset 4 -> 14) + 18 align bytes (-> 32)
    var raw = new byte[32];
    BitConverter.TryWriteBytes(raw.AsSpan(0, 4), 10u);
    BitConverter.TryWriteBytes(raw.AsSpan(4, 2), (ushort) 0xCAFE);
    raw[31] = 0x99;

    using var br = new SchemaBinaryReader(new MemoryStream(raw));
    var dst = ReadNewDynamicFixedRecord.ReadNew(br);
    Assert.AreEqual(10u, dst.FrameSize);
    Assert.AreEqual(0xCAFE, dst.Value);
    Assert.AreEqual(32, br.Position);
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("Deferred")]
  public partial class MemberFixedAndDynamicSkipArchive : IBinaryConvertible {
    [WPointerTo(nameof(DeferredBlock))]
    public uint DeferredPtr { get; private set; }

    public ulong JumpOffset { get; set; }

    public uint PayloadLen { get; set; }

    [SkipToPosition(nameof(JumpOffset), FillByte = 0x55)]
    [FixedSize(nameof(PayloadLen), FillByte = 0x77, AlignEnd = 0x20)]
    public ModChunkPayload? Chunk { get; set; }

    [RAtPointer(nameof(DeferredPtr))]
    [WDeferTo("Deferred")]
    [FixedSize(8, FillByte = 0xBB)]
    public ushort DeferredBlock { get; set; }
  }

  [BinarySchema]
  public partial class ModChunkPayload : IBinaryConvertible {
    public uint Tag { get; set; }
    public ushort Sub { get; set; }
  }

  [BinarySchema]
  public partial class ParentSizedRoot : IBinaryConvertible {
    public uint CertSize { get; set; }
    public ParentSizedChild Child { get; } = new();
  }

  [BinarySchema]
  [FixedSize(nameof(Parent.CertSize), FillByte = 0xCC)]
  public partial class ParentSizedChild
      : IBinaryConvertible, IChildOf<ParentSizedRoot> {
    [schema.binary.attributes.Ignore]
    public ParentSizedRoot Parent { get; set; } = null!;

    public ushort Kind { get; set; }
  }

  [Test]
  public async Task TestDynamicFixedSizeAndParentFrameRoundTrip() {
    static bool HasSpanRead(Type t)
      => t.GetInterfaces().Any(
          i => i.IsGenericType &&
               i.GetGenericTypeDefinition() == typeof(ISchemaSpanFastReadable<>));
    Assert.IsFalse(HasSpanRead(typeof(DynamicSizeContainer)));
    Assert.IsFalse(typeof(ISchemaSpanFastWritable).IsAssignableFrom(typeof(DynamicSizeContainer)));
    Assert.IsFalse(HasSpanRead(typeof(SignedDynamicSkipModel)));
    Assert.IsFalse(typeof(ISchemaSpanFastWritable).IsAssignableFrom(typeof(SignedDynamicSkipModel)));
    Assert.IsFalse(HasSpanRead(typeof(MemberFixedAndDynamicSkipArchive)));
    Assert.IsFalse(typeof(ISchemaSpanFastWritable).IsAssignableFrom(typeof(MemberFixedAndDynamicSkipArchive)));

    var dyn = new DynamicSizeContainer { TotalSize = 12, Value = 0x1234 };
    var bw = new SchemaBinaryWriter();
    dyn.Write(bw);
    var dynBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(12, dynBytes.Length);
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0xAA, 6), dynBytes[6..12]);
    await BinarySchemaAssert.WritesAndReadsIdentically(dyn);

    var parentRoot = new ParentSizedRoot {
        CertSize = 6,
        Child = { Kind = 0x4567 },
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(parentRoot);
  }

  [Test]
  public async Task TestMemberFixedSizeAlignEndDynamicSkipAndDeferredFrameRoundTrip() {
    var archive = new MemberFixedAndDynamicSkipArchive {
        JumpOffset = 20, // header = 4 + 8 + 4 = 16 -> skips 4 bytes [16..20] with 0x55
        PayloadLen = 10, // starts at 20, ends at 30 -> aligned end to next 0x20 multiple = 32
        Chunk = new ModChunkPayload { Tag = 0x11223344, Sub = 0x5566 },
        DeferredBlock = 0x7788,
    };

    var bw = new SchemaBinaryWriter();
    archive.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Inline: 16 header + 4 skip(0x55) + 6 chunk + 4 pad(0x77) + 2 align(0xEE/0x77) = 32,
    // plus DeferredBlock (FixedSize 8 filled with 0xBB) = 40 total.
    Assert.AreEqual(40, bytes.Length);
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0x55, 4), bytes[16..20]);
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0x77, 4), bytes[26..30]);
    CollectionAssert.AreEqual(Enumerable.Repeat((byte) 0xBB, 6), bytes[34..40]);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<MemberFixedAndDynamicSkipArchive>();
    Assert.AreEqual(20UL, dst.JumpOffset);
    Assert.AreEqual(10u, dst.PayloadLen);
    Assert.IsNotNull(dst.Chunk);
    Assert.AreEqual(0x11223344u, dst.Chunk!.Tag);
    Assert.AreEqual(0x5566, dst.Chunk.Sub);
    Assert.AreEqual(0x7788, dst.DeferredBlock);
  }

  [BinarySchema]
  public partial class SignedDynamicSkipModel : IBinaryConvertible {
    public int Offset { get; set; }

    [SkipToPosition(nameof(Offset))]
    public byte Value { get; set; }
  }

  [Test]
  public void TestNegativeDynamicSkipAndBackwardSeekThrow() {
    var neg = new SignedDynamicSkipModel { Offset = -1, Value = 5 };
    var bw = new SchemaBinaryWriter();
    Assert.Catch<Exception>(() => neg.Write(bw));

    using var br = new SchemaBinaryReader(new MemoryStream([0xFF, 0xFF, 0xFF, 0xFF, 0x05]));
    Assert.Catch<Exception>(() => br.ReadNew<SignedDynamicSkipModel>());

    var backwards = new MemberFixedAndDynamicSkipArchive {
        JumpOffset = 10, // less than header size 16
        PayloadLen = 6,
    };
    Assert.Catch<Exception>(() => backwards.Write(new SchemaBinaryWriter()));

    var u64Overflow = new MemberFixedAndDynamicSkipArchive {
        JumpOffset = ulong.MaxValue,
        PayloadLen = 6,
    };
    Assert.Catch<Exception>(() => u64Overflow.Write(new SchemaBinaryWriter()));
  }

  [BinarySchema]
  [Endianness(nameof(Bom))]
  [FixedSize(8)]
  public sealed partial class DynamicBomWithFixedSize : IBinaryConvertible {
    public ushort Bom { get; set; }
    public uint Value { get; set; }
  }

  [Test]
  public async Task TestDynamicBomEndiannessWithFixedSizeCapturesStartBeforeEndianSplit() {
    var big = new DynamicBomWithFixedSize { Bom = 0xFEFF, Value = 0x11223344u };
    var rtBig = await BinarySchemaAssert.WritesAndReadsIdentically(big, Endianness.BigEndian);
    Assert.AreEqual(0xFEFF, rtBig.Bom);
    Assert.AreEqual(0x11223344u, rtBig.Value);

    var little = new DynamicBomWithFixedSize { Bom = 0xFFFE, Value = 0x11223344u };
    var rtLittle = await BinarySchemaAssert.WritesAndReadsIdentically(little, Endianness.BigEndian);
    Assert.AreEqual(0xFFFE, rtLittle.Bom);
    Assert.AreEqual(0x11223344u, rtLittle.Value);
  }
}

