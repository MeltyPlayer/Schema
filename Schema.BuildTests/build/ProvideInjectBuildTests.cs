#nullable enable

using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;

namespace build;

internal partial class ProvideInjectBuildTests {
  public interface IGameConfig {
    bool HasExtra { get; }
  }

  public sealed class RuntimeGameConfig(bool hasExtra) : IGameConfig {
    public bool HasExtra { get; } = hasExtra;
  }

  public interface IModelHeader {
    byte ItemCount { get; }
    bool IncludeMagicTag { get; }
  }

  [BinarySchema]
  [BasePositionScope]
  [WEmitDeferredAtEnd("Payloads")]
  [ProvideToContext]
  public sealed partial class ArchiveRoot
      : IBinaryConvertible, IModelHeader {
    public byte Version { get; set; }

    public byte ItemCount { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool IncludeMagicTag { get; private set; }

    [Ignore]
    [ProvideToContext(typeof(IGameConfig))]
    public RuntimeGameConfig DerivedConfig => new(this.Version >= 2);

    public MiddleGroup Middle { get; } = new();

    public ArchiveRoot SetHeader(byte version, byte itemCount, bool includeTag) {
      this.Version = version;
      this.ItemCount = itemCount;
      this.IncludeMagicTag = includeTag;
      return this;
    }
  }

  [BinarySchema]
  public sealed partial class MiddleGroup : IBinaryConvertible {
    [WPointerTo(nameof(Leaf))]
    public uint LeafPtr { get; private set; }

    [RAtPointer(nameof(LeafPtr))]
    [WDeferTo("Payloads")]
    public DeepLeaf Leaf { get; } = new();
  }

  [BinarySchema]
  public sealed partial class DeepLeaf : IBinaryConvertible {
    [InjectFromContext]
    private IModelHeader header_ = null!;

    [InjectFromContext]
    private IGameConfig config_ = null!;

    [InjectFromContext]
    public int? CallerBias { get; set; }

    [Ignore]
    private bool IncludeTag => this.header_.IncludeMagicTag;

    [Ignore]
    private bool HasExtra => this.config_.HasExtra;

    [RElementCount(nameof(header_) + "." + nameof(IModelHeader.ItemCount))]
    public byte[] Items { get; set; } = [];

    [RIf(nameof(IncludeTag))]
    [NullTerminated]
    public string? Tag { get; set; }

    [RIf(nameof(HasExtra))]
    public ushort? Extra { get; set; }
  }

  [Test]
  public async Task TestZeroHopProvideAndInjectAcrossPositionScopeAndSectionsRoundTrips() {
    var root = new ArchiveRoot {
        Middle = {
            Leaf = {
                Items = [10, 20, 30],
                Tag = "HI",
                Extra = 0x1234,
            },
        },
    }.SetHeader(version: 2, itemCount: 3, includeTag: true);

    var bw = new SchemaBinaryWriter();
    root.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Header: Version(1) + ItemCount(1) + IncludeMagicTag(1) = 3
    // MiddleGroup.LeafPtr(4) -> relative ptr inside ArchiveRoot local space = 7
    // Section "Payloads" (emitted at ArchiveRoot end):
    //   Items(3) + "HI\0"(3) + Extra(2) = 8
    // Total = 3 + 4 + 8 = 15 bytes
    Assert.AreEqual(15, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    br.PushProvided(99);
    var read = br.ReadNew<ArchiveRoot>();
    br.PopProvided();

    Assert.AreEqual(2, read.Version);
    Assert.AreEqual(3, read.ItemCount);
    Assert.IsTrue(read.IncludeMagicTag);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 30 }, read.Middle.Leaf.Items);
    Assert.AreEqual("HI", read.Middle.Leaf.Tag);
    Assert.AreEqual((ushort) 0x1234, read.Middle.Leaf.Extra);
    Assert.AreEqual(99, read.Middle.Leaf.CallerBias);
  }

  [BinarySchema]
  [ProvideToContext]
  public sealed partial class SameInterfaceOuter : IBinaryConvertible, IModelHeader {
    public byte ItemCount { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool IncludeMagicTag { get; private set; }

    public SameInterfaceInner Inner { get; } = new();

    public SameInterfaceOuter Configure(byte count, bool includeTag) {
      this.ItemCount = count;
      this.IncludeMagicTag = includeTag;
      return this;
    }
  }

  [BinarySchema]
  [ProvideToContext]
  public sealed partial class SameInterfaceInner : IBinaryConvertible, IModelHeader {
    [InjectFromContext]
    private IModelHeader outerHeader_ = null!;

    public byte ItemCount { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool IncludeMagicTag => false;

    [RElementCount(nameof(outerHeader_) + "." + nameof(IModelHeader.ItemCount))]
    public byte[] OuterSizedItems { get; set; } = [];

    public InnerChild Child { get; } = new();

    public SameInterfaceInner Configure(byte innerCount) {
      this.ItemCount = innerCount;
      return this;
    }
  }

  [BinarySchema]
  public sealed partial class InnerChild : IBinaryConvertible {
    [InjectFromContext]
    private IModelHeader nearestHeader_ = null!;

    [RElementCount(nameof(nearestHeader_) + "." + nameof(IModelHeader.ItemCount))]
    public byte[] InnerSizedItems { get; set; } = [];
  }

  [Test]
  public async Task TestNestedProvideShadowsForChildrenWithoutShadowingSelf() {
    var outer = new SameInterfaceOuter {
        Inner = {
            OuterSizedItems = [1, 2, 3],
            Child = { InnerSizedItems = [9, 8] },
        },
    }.Configure(count: 3, includeTag: true);
    outer.Inner.Configure(innerCount: 2);

    var bw = new SchemaBinaryWriter();
    outer.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        new byte[] { 3, 1, 2, 0, 1, 2, 3, 9, 8 },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<SameInterfaceOuter>();

    CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, read.Inner.OuterSizedItems);
    CollectionAssert.AreEqual(new byte[] { 9, 8 }, read.Inner.Child.InnerSizedItems);
  }

  [BinarySchema]
  [ProvideToContext]
  public sealed partial class OuterAcrossLocalSpace : IBinaryConvertible, IModelHeader {
    public byte ItemCount { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool IncludeMagicTag => false;

    public LocalSpaceMiddle Mid { get; } = new();

    public OuterAcrossLocalSpace Configure(byte count) {
      this.ItemCount = count;
      return this;
    }
  }

  [BinarySchema]
  [BasePositionScope]
  public sealed partial class LocalSpaceMiddle : IBinaryConvertible {
    [WPointerTo(nameof(Leaf))]
    public uint LeafOffset { get; private set; }

    [RAtPointer(nameof(LeafOffset))]
    public LocalSpaceLeaf Leaf { get; } = new();
  }

  [BinarySchema]
  public sealed partial class LocalSpaceLeaf : IBinaryConvertible {
    [InjectFromContext]
    private IModelHeader header_ = null!;

    [RElementCount(nameof(header_) + "." + nameof(IModelHeader.ItemCount))]
    public byte[] Items { get; set; } = [];
  }

  [Test]
  public async Task TestProvideCrossesInnerPositionScopeRoundTrip() {
    var src = new OuterAcrossLocalSpace {
        Mid = { Leaf = { Items = [7, 8, 9] } },
    }.Configure(3);

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    // Outer ItemCount(1) + IncludeMagicTag(1) + Mid.LeafOffset(=4, relative to Mid start)(4) + Leaf.Items(3) = 9 bytes
    Assert.AreEqual(9, bytes.Length);
    CollectionAssert.AreEqual(new byte[] { 3, 0, 4, 0, 0, 0, 7, 8, 9 }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<OuterAcrossLocalSpace>();
    CollectionAssert.AreEqual(new byte[] { 7, 8, 9 }, dst.Mid.Leaf.Items);
  }

  public readonly record struct OptionalStructContext(int Magic);

  [BinarySchema]
  public partial class OptionalStructInjectContainer : IBinaryConvertible {
    [InjectFromContext]
    public OptionalStructContext? MissingContext { get; set; }

    public byte Value { get; set; }
  }

  [Test]
  public async Task TestMissingOptionalStructInjectStaysNull() {
    var bw = new SchemaBinaryWriter();
    new OptionalStructInjectContainer { Value = 42 }.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<OptionalStructInjectContainer>();
    Assert.That(read.MissingContext.HasValue, Is.False);
    Assert.That(read.Value, Is.EqualTo(42));
  }

  public enum StreamSlot : sbyte {
    Vertex = -1,
    Index = 0,
  }

  public interface ICountSource {
    byte Count { get; }
  }

  [BinarySchema]
  public sealed partial class KeyedCountProvider(byte count) : IBinaryConvertible, ICountSource {
    public byte Count { get; } = count;
  }

  [BinarySchema]
  public sealed partial class KeyedRoot : IBinaryConvertible {
    [ProvideToContext(typeof(ICountSource), StreamSlot.Vertex)]
    [ProvideToContext(typeof(ICountSource), "SharedStr")]
    public KeyedCountProvider VertexCfg { get; private set; } = new(0);

    [ProvideToContext(typeof(ICountSource), Key = StreamSlot.Index)]
    public KeyedCountProvider IndexCfg { get; private set; } = new(0);

    [ProvideToContext]
    public KeyedCountProvider DefaultCfg { get; private set; } = new(0);

    public KeyedChild Child { get; } = new();

    public void Configure(byte vCount, byte iCount, byte dCount) {
      this.VertexCfg = new KeyedCountProvider(vCount);
      this.IndexCfg = new KeyedCountProvider(iCount);
      this.DefaultCfg = new KeyedCountProvider(dCount);
    }
  }

  [BinarySchema]
  public sealed partial class KeyedChild : IBinaryConvertible {
    [InjectFromContext(StreamSlot.Vertex)]
    private ICountSource vertexSource_ = null!;

    [InjectFromContext(Key = StreamSlot.Index)]
    private ICountSource indexSource_ = null!;

    [InjectFromContext("SharedStr")]
    private ICountSource stringSource_ = null!;

    [InjectFromContext]
    private ICountSource defaultSource_ = null!;

    [InjectFromContext("OptionalMissing")]
    public ICountSource? OptionalMissing { get; set; }

    [RElementCount(nameof(vertexSource_) + "." + nameof(ICountSource.Count))]
    public byte[] Vertices { get; set; } = [];

    [RElementCount(nameof(indexSource_) + "." + nameof(ICountSource.Count))]
    public byte[] Indices { get; set; } = [];

    [RElementCount(nameof(stringSource_) + "." + nameof(ICountSource.Count))]
    public byte[] ShadowedViaStr { get; set; } = [];

    [RElementCount(nameof(defaultSource_) + "." + nameof(ICountSource.Count))]
    public byte[] Unkeyed { get; set; } = [];
  }

  [Test]
  public async Task TestKeyedProvideAndInjectRoundTrip() {
    var root = new KeyedRoot();
    root.Configure(vCount: 2, iCount: 3, dCount: 1);
    root.Child.Vertices = [10, 11];
    root.Child.Indices = [20, 21, 22];
    root.Child.ShadowedViaStr = [30, 31];
    root.Child.Unkeyed = [40];

    var bw = new SchemaBinaryWriter();
    root.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        new byte[] { 2, 3, 1, 10, 11, 20, 21, 22, 30, 31, 40 },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<KeyedRoot>();
    CollectionAssert.AreEqual(new byte[] { 10, 11 }, dst.Child.Vertices);
    CollectionAssert.AreEqual(new byte[] { 20, 21, 22 }, dst.Child.Indices);
    CollectionAssert.AreEqual(new byte[] { 30, 31 }, dst.Child.ShadowedViaStr);
    CollectionAssert.AreEqual(new byte[] { 40 }, dst.Child.Unkeyed);
    Assert.IsNull(dst.Child.OptionalMissing);
  }
}

