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
  [PositionOrigin]
  [WEmitDeferredAtEnd("Payloads")]
  [ProvideFromContext]
  public sealed partial class ArchiveRoot
      : IBinaryConvertible, IModelHeader {
    public byte Version { get; set; }

    public byte ItemCount { get; private set; }

    [IntegerFormat(SchemaIntegerType.Byte)]
    public bool IncludeMagicTag { get; private set; }

    [Ignore]
    [ProvideFromContext(typeof(IGameConfig))]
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
    [WDeferWithin("Payloads")]
    public DeepLeaf Leaf { get; } = new();
  }

  [BinarySchema]
  public sealed partial class DeepLeaf : IBinaryConvertible {
    [InjectIntoContext]
    private IModelHeader header_ = null!;

    [InjectIntoContext]
    private IGameConfig config_ = null!;

    [InjectIntoContext]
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
  [ProvideFromContext]
  public sealed partial class SameInterfaceOuter : IBinaryConvertible, IModelHeader {
    public byte ItemCount { get; private set; }

    [IntegerFormat(SchemaIntegerType.Byte)]
    public bool IncludeMagicTag { get; private set; }

    public SameInterfaceInner Inner { get; } = new();

    public SameInterfaceOuter Configure(byte count, bool includeTag) {
      this.ItemCount = count;
      this.IncludeMagicTag = includeTag;
      return this;
    }
  }

  [BinarySchema]
  [ProvideFromContext]
  public sealed partial class SameInterfaceInner : IBinaryConvertible, IModelHeader {
    [InjectIntoContext]
    private IModelHeader outerHeader_ = null!;

    public byte ItemCount { get; private set; }

    [IntegerFormat(SchemaIntegerType.Byte)]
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
    [InjectIntoContext]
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
  [ProvideFromContext]
  public sealed partial class OuterAcrossLocalSpace : IBinaryConvertible, IModelHeader {
    public byte ItemCount { get; private set; }

    [IntegerFormat(SchemaIntegerType.Byte)]
    public bool IncludeMagicTag => false;

    public LocalSpaceMiddle Mid { get; } = new();

    public OuterAcrossLocalSpace Configure(byte count) {
      this.ItemCount = count;
      return this;
    }
  }

  [BinarySchema]
  [PositionOrigin]
  public sealed partial class LocalSpaceMiddle : IBinaryConvertible {
    [WPointerTo(nameof(Leaf))]
    public uint LeafOffset { get; private set; }

    [RAtPointer(nameof(LeafOffset))]
    public LocalSpaceLeaf Leaf { get; } = new();
  }

  [BinarySchema]
  public sealed partial class LocalSpaceLeaf : IBinaryConvertible {
    [InjectIntoContext]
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
    [InjectIntoContext]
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
}

