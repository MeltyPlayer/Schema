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
}

