using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class PointerToTests {
  [BinarySchema]
  public partial class ParentImpl : IBinarySerializable {
    public Child Child { get; } = new();

    public int Field { get; set; }
  }

  [BinarySchema]
  public partial class Child : IChildOf<ParentImpl>, IBinarySerializable {
    public ParentImpl Parent { get; set; }

    [WPointerTo(nameof(Parent.Field))]
    private byte fieldPointer_;
  }


  [Test]
  public async Task TestPointerToThroughParent() {
    var parent = new ParentImpl();
    parent.Field = 12;

    var bw = new SchemaBinaryWriter();
    parent.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 1, 12, 0, 0, 0 }, bytes);
  }

  [BinarySchema]
  public partial class ParentTrackingChild : IBinarySerializable {
    [WPointerTo(nameof(Child))]
    public byte ChildPtr { get; private set; }

    [WSizeOfMember(nameof(Child))]
    public byte ChildSize { get; private set; }

    public ChildPointingBack Child { get; } = new();

    public int Field { get; set; }
  }

  [BinarySchema]
  public partial class ChildPointingBack :
      IChildOf<ParentTrackingChild>,
      IBinarySerializable {
    public ParentTrackingChild Parent { get; set; } = null!;

    [WPointerTo(nameof(Parent.Field))]
    public byte ParentFieldPtr { get; private set; }

    [WSizeOfMember(nameof(Parent.Field))]
    public byte ParentFieldSize { get; private set; }
  }

  [Test]
  public async Task TestUpwardParentPointerWorksWhenChildIsAlsoTracked() {
    var parent = new ParentTrackingChild { Field = 12 };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    parent.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 0: ChildPtr = 2
    // 1: ChildSize = 2
    // 2: Child.ParentFieldPtr = 4
    // 3: Child.ParentFieldSize = 4
    // 4..8: Field = 12
    CollectionAssert.AreEqual(new byte[] { 2, 2, 4, 4, 12, 0, 0, 0 }, bytes);
  }

  [BinarySchema]
  public partial class GrandParentTracked : IBinarySerializable {
    [WPointerTo(nameof(Middle))]
    public byte MiddlePtr { get; private set; }

    public MiddleTracked Middle { get; } = new();

    public ushort Footer { get; set; }
  }

  [BinarySchema]
  public partial class MiddleTracked :
      IChildOf<GrandParentTracked>,
      IBinarySerializable {
    public GrandParentTracked Parent { get; set; } = null!;

    [WSizeOfMember(nameof(Leaf))]
    public byte LeafSize { get; private set; }

    public LeafTracked Leaf { get; } = new();
  }

  [BinarySchema]
  public partial class LeafTracked :
      IChildOf<MiddleTracked>,
      IBinarySerializable {
    public MiddleTracked Parent { get; set; } = null!;

    [WPointerTo("Parent.Parent.Footer")]
    public byte FooterPtr { get; private set; }

    [WSizeOfMember("Parent.Parent.Footer")]
    public byte FooterSize { get; private set; }
  }

  [Test]
  public async Task TestMultiHopParentPointerThroughTrackedContainers() {
    var root = new GrandParentTracked { Footer = 0x1234 };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    root.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 0: MiddlePtr = 1
    // 1: Middle.LeafSize = 2
    // 2: Leaf.FooterPtr = 4
    // 3: Leaf.FooterSize = 2
    // 4..6: Footer = 0x34, 0x12
    CollectionAssert.AreEqual(new byte[] { 1, 2, 4, 2, 0x34, 0x12 }, bytes);
  }

  [BinarySchema]
  public partial class OuterLocalSpace : IBinarySerializable {
    public ushort Padding { get; set; }

    [WPointerTo("Inner.Data")]
    public byte OuterPtr { get; private set; }

    public InnerLocalSpace Inner { get; } = new();
  }

  [BinarySchema]
  [PositionOrigin]
  public partial class InnerLocalSpace : IBinarySerializable {
    [WPointerTo(nameof(Data))]
    public byte InnerPtr { get; private set; }

    public byte Data { get; set; }
  }

  [Test]
  public async Task TestPointerFromOuterPositionScopeIntoInnerPositionScope() {
    var outer = new OuterLocalSpace {
        Padding = 0xAAAA,
        Inner = { Data = 0x77 },
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    outer.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 0..2: Padding
    // 2: OuterPtr -> Inner.Data at abs offset 4 (relative to Outer PositionScope 0)
    // 3: Inner.InnerPtr -> Data at inner offset 1 (relative to Inner PositionScope 3)
    // 4: Inner.Data = 0x77
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0xAA, 4, 1, 0x77 }, bytes);
  }

  [BinarySchema]
  public partial class MixedBaseParent : IBinarySerializable {
    public ushort Header { get; set; }
    public byte Anchor { get; set; }
    public MixedBaseChild Child { get; } = new();
  }

  [BinarySchema]
  public partial class MixedBaseChild :
      IChildOf<MixedBaseParent>,
      IBinarySerializable {
    public MixedBaseParent Parent { get; set; } = null!;

    [WPointerTo(nameof(LocalData), Base = nameof(Parent.Anchor))]
    public byte RelOffset { get; private set; }

    public byte LocalData { get; set; }
  }

  [Test]
  public async Task TestMixedScopeHopsWithBaseAttribute() {
    var parent = new MixedBaseParent {
        Child = { LocalData = 0x99 },
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    parent.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 0..2: Header
    // 2: Anchor
    // 3: RelOffset = pos(LocalData=4) - pos(Anchor=2) = 2
    // 4: LocalData = 0x99
    CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 2, 0x99 }, bytes);
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("DeferredChildren")]
  public partial class ArrayAndQueueParent : IBinarySerializable {
    [WSizeOfMember(nameof(Items))]
    public byte ItemsSize { get; private set; }

    [ElementCount(SchemaIntegerType.Byte)]
    public ArrayChild[] Items { get; set; } = [];

    [WDeferWithin("DeferredChildren")]
    public DeferredChild? Deferred { get; set; }

    public byte Footer { get; set; }
  }

  [BinarySchema]
  public partial class ArrayChild :
      IChildOf<ArrayAndQueueParent>,
      IBinarySerializable {
    public ArrayAndQueueParent Parent { get; set; } = null!;

    [WPointerTo(nameof(Parent.Footer))]
    public byte FooterPtr { get; private set; }

    public byte Value { get; set; }
  }

  [BinarySchema]
  public partial class DeferredChild :
      IChildOf<ArrayAndQueueParent>,
      IBinarySerializable {
    public ArrayAndQueueParent Parent { get; set; } = null!;

    [WPointerTo(nameof(Parent.Footer))]
    public byte DeferredFooterPtr { get; private set; }

    [WSizeOfMember(nameof(Parent.Items))]
    public byte DeferredItemsSize { get; private set; }
  }

  [Test]
  public async Task TestUpwardParentPointersInsideTrackedArrayAndDeferredQueue() {
    var parent = new ArrayAndQueueParent {
        Items = [new ArrayChild { Value = 0xA1 }, new ArrayChild { Value = 0xA2 }],
        Deferred = new DeferredChild(),
        Footer = 0x7E,
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    parent.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 0: ItemsSize = 4
    // 1: Items count = 2
    // 2..4: Items[0]: FooterPtr=6, Value=0xA1
    // 4..6: Items[1]: FooterPtr=6, Value=0xA2
    // 6: Footer = 0x7E
    // 7..9: Deferred (queue emitted at end): DeferredFooterPtr=6, DeferredItemsSize=4
    CollectionAssert.AreEqual(
        new byte[] {
            4,
            2,
            6, 0xA1,
            6, 0xA2,
            0x7E,
            6, 4,
        },
        bytes);
  }
}