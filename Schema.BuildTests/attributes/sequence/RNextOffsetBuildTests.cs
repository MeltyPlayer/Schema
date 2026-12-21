#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;

namespace build;

public partial class RNextOffsetBuildTests {
  [BinarySchema]
  public sealed partial class StandaloneNode : IBinaryDeserializable {
    public uint NextOffset { get; set; }
    public uint Value { get; set; }
  }

  [BinarySchema]
  public sealed partial class StandaloneInlineRoot : IBinaryDeserializable {
    public uint Header { get; set; }

    [RNextOffset(nameof(StandaloneNode.NextOffset))]
    public List<StandaloneNode> Nodes { get; } = [];

    public uint InlineTail { get; set; }
  }

  [BinarySchema]
  public sealed partial class WrappedPointerOrNullRoot : IBinaryDeserializable {
    public uint HeadPtr { get; set; }

    [RAtPointerOrNull(nameof(HeadPtr))]
    [RNextOffset(nameof(StandaloneNode.NextOffset))]
    public StandaloneNode[]? Nodes { get; set; }

    public uint Tail { get; set; }
  }

  [BinarySchema]
  public sealed partial class BoundedNextOffsetRoot : IBinaryDeserializable {
    private byte maxCount_;

    [RElementCount(nameof(maxCount_))]
    [RNextOffset(nameof(StandaloneNode.NextOffset))]
    public List<StandaloneNode> Bounded { get; } = [];

    public uint AfterInlineNode0 { get; set; }
  }

  [BinarySchema]
  public sealed partial class ConstAndImmediateBoundedRoot : IBinaryDeserializable {
    [ElementCount(2u)]
    [RNextOffset(nameof(StandaloneNode.NextOffset))]
    public StandaloneNode[] TwoMax { get; set; } = [];

    [ElementCount(IntegerType.Byte)]
    [RNextOffset(nameof(StandaloneNode.NextOffset))]
    public ImmutableArray<StandaloneNode> ImmediateBounded { get; set; }
  }

  [BinarySchema]
  [BasePositionScope]
  public sealed partial class SelfScopedNode : IBinaryDeserializable {
    public int SelfRelNext { get; set; }

    private uint payloadRelPtr_;

    [RAtPointer(nameof(payloadRelPtr_))]
    public uint Payload { get; set; }
  }

  [BinarySchema]
  public sealed partial class SelfRelativeAndScopeRoot : IBinaryDeserializable {
    [RNextOffset(nameof(SelfScopedNode.SelfRelNext), NullValue = -1, SelfRelative = true)]
    public List<SelfScopedNode> Nodes { get; } = [];

    public uint InlineAfterNode0 { get; set; }
  }

  [BinarySchema]
  public sealed partial class TransformedNextOffsetRoot : IBinaryDeserializable {
    public uint DataBase { get; set; }

    [RNextOffset(
        nameof(StandaloneNode.NextOffset),
        Base = nameof(DataBase),
        BytesPerUnit = 2,
        PointerOrigin = 4,
        OffsetBias = 2,
        AddressMask = 0xFFFF)]
    public List<StandaloneNode> ScaledNodes { get; } = [];

    [RNextOffset(nameof(StandaloneNode.NextOffset), FromEnd = true)]
    public List<StandaloneNode> FromEndNodes { get; } = [];
  }

  [BinarySchema]
  public sealed partial record ReadNewNode(
      uint NextOffset,
      ushort Code) : IBinaryDeserializable<ReadNewNode>;

  [BinarySchema]
  public sealed partial class ReadNewLinkedRoot : IBinaryDeserializable<ReadNewLinkedRoot> {
    public uint MagicTag { get; init; }

    [RNextOffset(nameof(ReadNewNode.NextOffset))]
    public ImmutableArray<ReadNewNode> Nodes { get; init; }
  }

  [BinarySchema]
  public sealed partial class ChildIndexedNode : IBinaryDeserializable, IIndexed, IChildOf<ChildLinkedRoot> {
    public uint NextOffset { get; set; }
    public ushort Code { get; set; }

    [Ignore]
    public int Index { get; set; }

    [Ignore]
    public ChildLinkedRoot Parent { get; set; } = null!;
  }

  [BinarySchema]
  public sealed partial class ChildLinkedRoot : IBinaryDeserializable {
    public uint MagicTag { get; set; }

    [RNextOffset(nameof(ChildIndexedNode.NextOffset))]
    public List<ChildIndexedNode> Nodes { get; } = [];
  }

  [Test]
  public void TestStandaloneInlineChainAndCursorRestoration() {
    // Buffer layout (32 bytes):
    //  0..3:   Header = 0x11223344
    //  4..11:  Node[0] (NextOffset=20, Value=100)
    //  12..15: InlineTail = 0xAABBCCDD  (immediately after Node[0]!)
    //  16..19: padding
    //  20..27: Node[1] (NextOffset=0 -> NullValue, Value=200)
    var raw = new byte[28];
    BitConverter.TryWriteBytes(raw.AsSpan(0, 4), 0x11223344u);
    BitConverter.TryWriteBytes(raw.AsSpan(4, 4), 20u);
    BitConverter.TryWriteBytes(raw.AsSpan(8, 4), 100u);
    BitConverter.TryWriteBytes(raw.AsSpan(12, 4), 0xAABBCCDDu);
    BitConverter.TryWriteBytes(raw.AsSpan(20, 4), 0u);
    BitConverter.TryWriteBytes(raw.AsSpan(24, 4), 200u);

    using var br = new SchemaBinaryReader(new MemoryStream(raw));
    var root = new StandaloneInlineRoot();
    root.Read(br);

    Assert.That(root.Header, Is.EqualTo(0x11223344u));
    Assert.That(root.Nodes, Has.Count.EqualTo(2));
    Assert.That(root.Nodes[0].Value, Is.EqualTo(100u));
    Assert.That(root.Nodes[1].Value, Is.EqualTo(200u));
    Assert.That(root.InlineTail, Is.EqualTo(0xAABBCCDDu));
  }

  [Test]
  public void TestWrappedPointerOrNullChain() {
    // Case 1: HeadPtr == 0 -> null Nodes, Tail still read at offset 4
    var rawNull = new byte[8];
    BitConverter.TryWriteBytes(rawNull.AsSpan(0, 4), 0u);
    BitConverter.TryWriteBytes(rawNull.AsSpan(4, 4), 0xCAFEBABEu);
    using (var br = new SchemaBinaryReader(new MemoryStream(rawNull))) {
      var root = new WrappedPointerOrNullRoot { Nodes = [] };
      root.Read(br);
      Assert.That(root.Nodes, Is.Null);
      Assert.That(root.Tail, Is.EqualTo(0xCAFEBABEu));
    }

    // Case 2: HeadPtr == 8 -> reads Node[0]@8 (next=16) -> Node[1]@16 (next=0), restores to 4 -> Tail
    var rawNonNull = new byte[24];
    BitConverter.TryWriteBytes(rawNonNull.AsSpan(0, 4), 8u);
    BitConverter.TryWriteBytes(rawNonNull.AsSpan(4, 4), 0xCAFEBABEu);
    BitConverter.TryWriteBytes(rawNonNull.AsSpan(8, 4), 16u);
    BitConverter.TryWriteBytes(rawNonNull.AsSpan(12, 4), 10u);
    BitConverter.TryWriteBytes(rawNonNull.AsSpan(16, 4), 0u);
    BitConverter.TryWriteBytes(rawNonNull.AsSpan(20, 4), 20u);
    using (var br = new SchemaBinaryReader(new MemoryStream(rawNonNull))) {
      var root = new WrappedPointerOrNullRoot();
      root.Read(br);
      Assert.That(root.Nodes, Is.Not.Null.And.Length.EqualTo(2));
      Assert.That(root.Nodes![0].Value, Is.EqualTo(10u));
      Assert.That(root.Nodes[1].Value, Is.EqualTo(20u));
      Assert.That(root.Tail, Is.EqualTo(0xCAFEBABEu));
    }
  }

  [Test]
  public void TestBoundedMaxCountZeroStopsBeforeSeekAndTerminatesEarlyOnNull() {
    // 1) MaxCount == 0: reads 0 nodes, preserves inline cursor immediately to offset 1
    var rawZero = new byte[5];
    rawZero[0] = 0;
    BitConverter.TryWriteBytes(rawZero.AsSpan(1, 4), 0x12345678u);
    using (var br = new SchemaBinaryReader(new MemoryStream(rawZero))) {
      var root = new BoundedNextOffsetRoot();
      root.Read(br);
      Assert.That(root.Bounded, Is.Empty);
      Assert.That(root.AfterInlineNode0, Is.EqualTo(0x12345678u));
    }

    // 2) MaxCount == 1 even when Node[0].NextOffset points out of bounds (999999) -> MUST NOT seek past Node[0]!
    var rawOne = new byte[13];
    rawOne[0] = 1;
    BitConverter.TryWriteBytes(rawOne.AsSpan(1, 4), 999999u);
    BitConverter.TryWriteBytes(rawOne.AsSpan(5, 4), 42u);
    BitConverter.TryWriteBytes(rawOne.AsSpan(9, 4), 0x87654321u);
    using (var br = new SchemaBinaryReader(new MemoryStream(rawOne))) {
      var root = new BoundedNextOffsetRoot();
      root.Read(br);
      Assert.That(root.Bounded, Has.Count.EqualTo(1));
      Assert.That(root.Bounded[0].Value, Is.EqualTo(42u));
      Assert.That(root.AfterInlineNode0, Is.EqualTo(0x87654321u));
    }

    // 3) MaxCount == 5 terminates early at 2 nodes when Node[1].NextOffset == 0
    var rawEarly = new byte[21];
    rawEarly[0] = 5;
    BitConverter.TryWriteBytes(rawEarly.AsSpan(1, 4), 13u);
    BitConverter.TryWriteBytes(rawEarly.AsSpan(5, 4), 11u);
    BitConverter.TryWriteBytes(rawEarly.AsSpan(9, 4), 0x55667788u);
    BitConverter.TryWriteBytes(rawEarly.AsSpan(13, 4), 0u);
    BitConverter.TryWriteBytes(rawEarly.AsSpan(17, 4), 22u);
    using (var br = new SchemaBinaryReader(new MemoryStream(rawEarly))) {
      var root = new BoundedNextOffsetRoot();
      root.Read(br);
      Assert.That(root.Bounded, Has.Count.EqualTo(2));
      Assert.That(root.Bounded[0].Value, Is.EqualTo(11u));
      Assert.That(root.Bounded[1].Value, Is.EqualTo(22u));
      Assert.That(root.AfterInlineNode0, Is.EqualTo(0x55667788u));
    }
  }

  [Test]
  public void TestConstAndImmediateBoundedChains() {
    // Const count 2 stops at 2 nodes even though Node[1].NextOffset != 0, restores to end of TwoMax's Node[0] (offset 8),
    // then ImmediateBounded reads count=1 @8 + ImmediateBounded Node[0] @9..16.
    // TwoMax Node[1] sits @20..27.
    var raw = new byte[28];
    // TwoMax Node[0] @0..7: next=20, val=1
    BitConverter.TryWriteBytes(raw.AsSpan(0, 4), 20u);
    BitConverter.TryWriteBytes(raw.AsSpan(4, 4), 1u);
    // ImmediateBounded count=1 @8, Node[0] @9..16 (next=999, val=3)
    raw[8] = 1;
    BitConverter.TryWriteBytes(raw.AsSpan(9, 4), 999u);
    BitConverter.TryWriteBytes(raw.AsSpan(13, 4), 3u);
    // TwoMax Node[1] @20..27: next=777 (stopped by count=2!), val=2
    BitConverter.TryWriteBytes(raw.AsSpan(20, 4), 777u);
    BitConverter.TryWriteBytes(raw.AsSpan(24, 4), 2u);

    using var br = new SchemaBinaryReader(new MemoryStream(raw));
    var root = new ConstAndImmediateBoundedRoot();
    root.Read(br);
    Assert.That(root.TwoMax, Has.Length.EqualTo(2));
    Assert.That(root.TwoMax[0].Value, Is.EqualTo(1u));
    Assert.That(root.TwoMax[1].Value, Is.EqualTo(2u));
    Assert.That(root.ImmediateBounded.Length, Is.EqualTo(1));
    Assert.That(root.ImmediateBounded[0].Value, Is.EqualTo(3u));
  }

  [Test]
  public void TestSelfRelativeBackwardJumpAndNodeBasePositionScope() {
    // SelfScopedNode inline size is 8 bytes (SelfRelNext + payloadRelPtr_).
    // Buffer (40 bytes):
    //  0..7:   Node[0] @0  (SelfRelNext = +28 -> 28, payloadRelPtr_ = 12 -> abs 12)
    //  8..11:  InlineAfterNode0 = 0xDEADBEEFu (right after Node[0] inline fields 0..7!)
    //  12..15: Node[0].Payload = 111u
    //  16..23: Node[2] @16 (SelfRelNext = -1 -> NullValue, payloadRelPtr_ = 8 -> abs 24)
    //  24..27: Node[2].Payload = 333u
    //  28..35: Node[1] @28 (SelfRelNext = -12 -> 16 (backward jump!), payloadRelPtr_ = 8 -> abs 36)
    //  36..39: Node[1].Payload = 222u
    var raw = new byte[40];
    // Node[0] @0
    BitConverter.TryWriteBytes(raw.AsSpan(0, 4), 28);
    BitConverter.TryWriteBytes(raw.AsSpan(4, 4), 12u);
    BitConverter.TryWriteBytes(raw.AsSpan(8, 4), 0xDEADBEEFu);
    BitConverter.TryWriteBytes(raw.AsSpan(12, 4), 111u);
    // Node[2] @16
    BitConverter.TryWriteBytes(raw.AsSpan(16, 4), -1);
    BitConverter.TryWriteBytes(raw.AsSpan(20, 4), 8u);
    BitConverter.TryWriteBytes(raw.AsSpan(24, 4), 333u);
    // Node[1] @28
    BitConverter.TryWriteBytes(raw.AsSpan(28, 4), -12);
    BitConverter.TryWriteBytes(raw.AsSpan(32, 4), 8u);
    BitConverter.TryWriteBytes(raw.AsSpan(36, 4), 222u);

    using var br = new SchemaBinaryReader(new MemoryStream(raw));
    var root = new SelfRelativeAndScopeRoot();
    root.Read(br);

    Assert.That(root.Nodes, Has.Count.EqualTo(3));
    Assert.That(root.Nodes[0].Payload, Is.EqualTo(111u));
    Assert.That(root.Nodes[1].Payload, Is.EqualTo(222u));
    Assert.That(root.Nodes[2].Payload, Is.EqualTo(333u));
    Assert.That(root.InlineAfterNode0, Is.EqualTo(0xDEADBEEFu));
  }

  [Test]
  public void TestBaseBytesPerUnitOriginBiasMaskAndFromEnd() {
    // ScaledNodes:
    //  0..3:  DataBase = 10
    //  4..11: Node[0]:
    //    Mask 0xFFFF keeps low 16 bits. Suppose Node[1] is at offset 30.
    //    Formula: DataBase + (((raw & 0xFFFF) * 2 - 4) + 2) == 30
    //      => raw_masked * 2 - 2 = 20 => raw_masked = 11 => with high garbage bits 0x1234000B!
    //  FromEndNodes (buffer total length = 40):
    //    Starts @12: Node[0] (NextOffset = 8 -> FromEnd => 40 - 8 = 32; Value = 500)
    //    Node[1] @32 (NextOffset = 0, Value = 600) -> waits: 32..39 = 8 bytes, wait ScaledNodes Node[1] @30 conflicts!
    // Put ScaledNodes Node[1] @20: DataBase (10) + ((raw_masked*2 - 4) + 2) = 20 => raw_masked*2 - 2 = 10 => raw_masked = 6 -> 0xABCD0006!
    // Buffer length = 40:
    //  0..3:   DataBase = 10
    //  4..11:  ScaledNodes[0] (NextOffset=0xABCD0006, Value=101)
    //  12..19: FromEndNodes[0] (NextOffset=8 -> 40-8=32, Value=501)
    //  20..27: ScaledNodes[1] (NextOffset=0, Value=202)
    //  32..39: FromEndNodes[1] (NextOffset=0, Value=602)
    var raw = new byte[40];
    BitConverter.TryWriteBytes(raw.AsSpan(0, 4), 10u);
    BitConverter.TryWriteBytes(raw.AsSpan(4, 4), 0xABCD0006u);
    BitConverter.TryWriteBytes(raw.AsSpan(8, 4), 101u);
    BitConverter.TryWriteBytes(raw.AsSpan(12, 4), 8u);
    BitConverter.TryWriteBytes(raw.AsSpan(16, 4), 501u);
    BitConverter.TryWriteBytes(raw.AsSpan(20, 4), 0u);
    BitConverter.TryWriteBytes(raw.AsSpan(24, 4), 202u);
    BitConverter.TryWriteBytes(raw.AsSpan(32, 4), 0u);
    BitConverter.TryWriteBytes(raw.AsSpan(36, 4), 602u);

    using var br = new SchemaBinaryReader(new MemoryStream(raw));
    var root = new TransformedNextOffsetRoot();
    root.Read(br);

    Assert.That(root.ScaledNodes, Has.Count.EqualTo(2));
    Assert.That(root.ScaledNodes[0].Value, Is.EqualTo(101u));
    Assert.That(root.ScaledNodes[1].Value, Is.EqualTo(202u));
    Assert.That(root.FromEndNodes, Has.Count.EqualTo(2));
    Assert.That(root.FromEndNodes[0].Value, Is.EqualTo(501u));
    Assert.That(root.FromEndNodes[1].Value, Is.EqualTo(602u));
  }

  [Test]
  public void TestReadNewContainerWithIndexedNodesAndMutableChildOf() {
    // 0..3: MagicTag = 77
    // 4..9: Node[0] (NextOffset=12, Code=10)
    // 12..17: Node[1] (NextOffset=0, Code=20)
    var raw = new byte[18];
    BitConverter.TryWriteBytes(raw.AsSpan(0, 4), 77u);
    BitConverter.TryWriteBytes(raw.AsSpan(4, 4), 12u);
    BitConverter.TryWriteBytes(raw.AsSpan(8, 2), (ushort) 10);
    BitConverter.TryWriteBytes(raw.AsSpan(12, 4), 0u);
    BitConverter.TryWriteBytes(raw.AsSpan(16, 2), (ushort) 20);

    using (var br = new SchemaBinaryReader(new MemoryStream(raw))) {
      var root = ReadNewLinkedRoot.ReadNew(br);

      Assert.That(root.MagicTag, Is.EqualTo(77u));
      Assert.That(root.Nodes.Length, Is.EqualTo(2));
      Assert.That(root.Nodes[0].Code, Is.EqualTo(10));
      Assert.That(root.Nodes[1].Code, Is.EqualTo(20));
    }

    using (var br2 = new SchemaBinaryReader(new MemoryStream(raw))) {
      var childRoot = new ChildLinkedRoot();
      childRoot.Read(br2);

      Assert.That(childRoot.MagicTag, Is.EqualTo(77u));
      Assert.That(childRoot.Nodes, Has.Count.EqualTo(2));
      Assert.That(childRoot.Nodes[0].Code, Is.EqualTo(10));
      Assert.That(childRoot.Nodes[0].Index, Is.EqualTo(0));
      Assert.That(object.ReferenceEquals(childRoot.Nodes[0].Parent, childRoot), Is.True);
      Assert.That(childRoot.Nodes[1].Code, Is.EqualTo(20));
      Assert.That(childRoot.Nodes[1].Index, Is.EqualTo(1));
      Assert.That(object.ReferenceEquals(childRoot.Nodes[1].Parent, childRoot), Is.True);
    }
  }

  [Test]
  public void TestCycleDetectionThrowsInvalidDataException() {
    // Self-cycle: Header=0, Node[0]@4 points to itself (NextOffset=4)
    var selfCycle = new byte[16];
    BitConverter.TryWriteBytes(selfCycle.AsSpan(4, 4), 4u);
    using (var br = new SchemaBinaryReader(new MemoryStream(selfCycle))) {
      var root = new StandaloneInlineRoot();
      Assert.Throws<InvalidDataException>(() => root.Read(br));
    }

    // 2-node cycle: Header=0, Node[0]@4 -> 12, Node[1]@12 -> 4
    var twoNodeCycle = new byte[20];
    BitConverter.TryWriteBytes(twoNodeCycle.AsSpan(4, 4), 12u);
    BitConverter.TryWriteBytes(twoNodeCycle.AsSpan(12, 4), 4u);
    using (var br = new SchemaBinaryReader(new MemoryStream(twoNodeCycle))) {
      var root = new StandaloneInlineRoot();
      Assert.Throws<InvalidDataException>(() => root.Read(br));
    }
  }
}

