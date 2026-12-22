using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.util.asserts;


namespace schema.binary.writer;

public sealed class SchemaBinaryWriterContextTests {
  [Test]
  public async Task TestPushAddAndPopSectionPreservesScopeEndiannessAndOrder() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushDeferredScope("Strings");
    bw.PushDeferredScope("Payloads");

    // Emit pointer at root to nested member "Child.Label"
    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "Child.Label");

    bw.MarkStartOfMember("Child");
    bw.PushContainerEndianness(Endianness.BigEndian);
    // Child adds to "Payloads"; inside Payloads, SubChild cascades into "Strings"
    bw.DeferTo("Payloads", _bw => {
      _bw.PushContainerEndianness(Endianness.LittleEndian);
      // Should use LittleEndian (Child's CONTAINER overridden by SubChild's CONTAINER)
      _bw.WriteUInt16(0x1122);
      _bw.DeferTo("Strings", __bw => {
        __bw.WriteUInt16(0x3344);
      });
      _bw.PopEndianness();
    });
    bw.DeferTo("Strings", _bw => {
      _bw.MarkStartOfMember("Label");
      // Uses Child's CONTAINER BigEndian (even though Payloads ran LittleEndian)
      _bw.WriteUInt16(0x5566);
      _bw.MarkEndOfMember();
    });
    bw.PopEndianness();
    bw.MarkEndOfMember();

    bw.PopAndEmitDeferredScope("Payloads");
    bw.PopAndEmitDeferredScope("Strings");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // Layout:
    // 0..4: LE uint ptr to Child.Label = 6
    // 4..6: Payloads: LE ushort 0x1122 -> [0x22, 0x11]
    // 6..8: Strings #1 (from Child, queued before Payloads emitted): BE ushort 0x5566 -> [0x55, 0x66]
    // 8..10: Strings #2 (from Payloads cascade): LE ushort 0x3344 -> [0x44, 0x33]
    CollectionAssert.AreEqual(
        new byte[] {
            6, 0, 0, 0,
            0x22, 0x11,
            0x55, 0x66,
            0x44, 0x33,
        },
        bytes);
  }

  [Test]
  public async Task TestPushAndPopMemberScopeIsolatesSequenceElementsAndSupportsParentHops() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushDeferredScope("Strings");

    bw.WritePointerToMemberRelativeToScope(IntegerType.UInt16, "Shared");

    for (var i = 0; i < 2; ++i) {
      var val = (byte) (0xA0 + i);
      bw.PushMemberScope();
      bw.WritePointerToMemberRelativeToScope(IntegerType.Byte, "Item");
      bw.WritePointerToMemberRelativeToScope(
          IntegerType.Byte,
          "Shared",
          parentScopeHops: 1);
      bw.DeferTo("Strings", _bw => {
        _bw.MarkStartOfMember("Item");
        _bw.WriteByte(val);
        _bw.MarkEndOfMember();
      });
      bw.PopMemberScope();
    }

    bw.MarkStartOfMember("Shared");
    bw.WriteByte(0xFF);
    bw.MarkEndOfMember();

    bw.PopAndEmitDeferredScope("Strings");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(
        new byte[] {
            6, 0,
            7, 6,
            8, 6,
            0xFF,
            0xA0, 0xA1,
        },
        bytes);
  }

  [Test]
  public async Task TestNestedSameNameSectionShadowsParentAndRestores() {
    var bw = new SchemaBinaryWriter();
    bw.PushDeferredScope("Data");
    bw.DeferTo("Data", _bw => _bw.WriteByte(1));

    // Inner scope shadows "Data"
    bw.PushDeferredScope("Data");
    bw.DeferTo("Data", _bw => _bw.WriteByte(2));
    bw.PopAndEmitDeferredScope("Data");

    bw.DeferTo("Data", _bw => _bw.WriteByte(3));
    bw.PopAndEmitDeferredScope("Data");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 2, 1, 3 }, bytes);
  }

  [Test]
  public void TestUnemittedSectionThrowsInvalidOperationOnCompleteWithoutDeadlock() {
    var bw = new SchemaBinaryWriter();
    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "MissingTarget");
    bw.DeferTo("Unemitted", _bw => {
      _bw.MarkStartOfMember("MissingTarget");
      _bw.WriteByte(1);
      _bw.MarkEndOfMember();
    });

    using var ms = new MemoryStream();
    var ex = Assert.Throws<InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("Unemitted", ex!.Message);
  }

  [Test]
  public void TestMissingTargetMemberThrowsInvalidOperationWithoutDeadlock() {
    var bw = new SchemaBinaryWriter();
    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "NeverWrittenMember");

    using var ms = new MemoryStream();
    var ex = Assert.Throws<InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("NeverWrittenMember", ex!.Message);
  }

  [Test]
  public void TestLocalSpaceActsAsSectionLeafBoundary() {
    var bw = new SchemaBinaryWriter();
    bw.PushDeferredScope("Strings");

    bw.PushBasePositionScope();
    // Adding inside a new local space cannot escape to outer "Strings"!
    bw.DeferTo("Strings", _bw => _bw.WriteByte(0x42));
    bw.PopBasePositionScope();

    bw.PopAndEmitDeferredScope("Strings");

    using var ms = new MemoryStream();
    var ex = Assert.Throws<InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("Strings", ex!.Message);
  }

  [Test]
  public async Task TestScopedWriteSharesWriteContextAndWritesToEmittingWriter() {
    var bw = new SchemaBinaryWriter();
    bw.PushDeferredScope("Tail");

    var subSizePatch = bw.ReservePatch(IntegerType.Byte);
    var subSize = bw.ScopedWrite(() => {
      bw.WriteByte(0x11);
      bw.DeferTo("Tail", _bw => _bw.WriteByte(0x22));
    });
    bw.ResolvePatch(subSizePatch, subSize);

    bw.PopAndEmitDeferredScope("Tail");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // ScopedWrite only measured 0x11 (length 1); 0x22 wrote to outer Tail!
    CollectionAssert.AreEqual(new byte[] { 1, 0x11, 0x22 }, bytes);
  }

  [Test]
  public async Task TestMarkSharedMemberResolvesDeferredScopeNode() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushDeferredScope("Deferred");

    bw.PushTrackedContainerScope(cascadeToChildren: true);
    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "SecondRef.Inner");

    var sharedKey = new object();
    Asserts.True(bw.TryBeginSharedWrite(sharedKey, out var handle));
    bw.DeferTo("Deferred", _bw => {
      _bw.BeginSharedWrite(handle);
      _bw.MarkStartOfMember("Payload");
      _bw.PushTrackedContainerScope();
      _bw.WriteByte(0x11);
      _bw.MarkStartOfMember("Inner");
      _bw.WriteByte(0x22);
      _bw.MarkEndOfMember();
      _bw.PopContainerScope();
      _bw.MarkEndOfMember();
      _bw.EndSharedWrite(handle);
    });
    bw.MarkSharedMember("FirstRef", handle);

    Asserts.False(bw.TryBeginSharedWrite(sharedKey, out var secondHandle));
    bw.MarkSharedMember("SecondRef", secondHandle);
    bw.PopContainerScope();

    bw.PopAndEmitDeferredScope("Deferred");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // Pointer (4 bytes) -> 0x11 at offset 4 -> Inner (0x22) at offset 5
    CollectionAssert.AreEqual(new byte[] { 5, 0, 0, 0, 0x11, 0x22 }, bytes);
  }

  [Test]
  public void TestDefaultWriterHandlesAreInvalid() {
    WriterLabel defaultLabel = default;
    WriterPatch defaultPatch = default;
    SharedWriteHandle defaultShared = default;

    Assert.IsFalse(defaultLabel.IsValid);
    Assert.AreEqual(-1, defaultLabel.Id);
    Assert.AreEqual(WriterLabel.Invalid, defaultLabel);

    Assert.IsFalse(defaultPatch.IsValid);
    Assert.AreEqual(-1, defaultPatch.Id);
    Assert.AreEqual(WriterPatch.Invalid, defaultPatch);

    Assert.IsFalse(defaultShared.IsValid);
    Assert.AreEqual(-1, defaultShared.Id);
    Assert.AreEqual(SharedWriteHandle.Invalid, defaultShared);

    Assert.IsTrue(new WriterLabel(0).IsValid);
    Assert.IsTrue(new WriterPatch(0).IsValid);
    Assert.IsTrue(new SharedWriteHandle(0).IsValid);
  }

  [Test]
  public async Task TestBinarySchemaAssertPartialLengthAndAssertsMessages() {
    var ex = Assert.Throws<Asserts.AssertionException>(
        () => Asserts.Equal([1, 2], [1, 3]));
    StringAssert.Contains("at index 1.", ex!.Message);
    Assert.IsNotNull(new Asserts.AssertionException("x").StackTrace);

    var partialBytes = new byte[] { 1, 2, 0, 0 };
    await BinarySchemaAssert.ReadsAndWritesIdentically(
        new SchemaBinaryReader(partialBytes),
        new DummyTrailingWriter(),
        assertExactLength: false);
  }

  private sealed class DummyTrailingWriter : IBinaryConvertible {
    public void Read(IBinaryReader br) {
      br.AssertByte(1);
      br.AssertByte(2);
    }

    public void Write(IBinaryWriter bw) {
      bw.WriteByte(1);
      bw.WriteByte(2);
      bw.WriteByte(99);
    }
  }

  [Test]
  public async Task TestWriteComputedFixupAndNestedFixupsAndFillByteAndAsyncToken() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    var docStart = bw.CreateLabel();
    var bodyStart = bw.CreateLabel();
    var bodyEnd = bw.CreateLabel();
    var docEnd = bw.CreateLabel();

    bw.MarkLabel(docStart);
    bw.WriteComputedFixup(
        IntegerType.Byte,
        docStart,
        docEnd,
        span => {
          long sum = 0;
          for (var i = 1; i < span.Length; ++i) {
            sum += span[i];
          }
          return sum & 0xFF;
        });
    bw.WritePointerToLabel(IntegerType.Byte, bodyStart);

    bw.Align(4, 0xFF);
    bw.MarkLabel(bodyStart);
    bw.WriteComputedFixup(
        IntegerType.Byte,
        bodyStart,
        bodyEnd,
        span => span[1] ^ span[2]);
    bw.WriteByte(0x12);
    bw.WriteByte(0x34);
    bw.MarkLabel(bodyEnd);
    bw.WriteRepeated(0xAA, 2);
    bw.MarkLabel(docEnd);

    using var ms = new MemoryStream();
    await bw.CompleteAndCopyToAsync(ms, CancellationToken.None);
    var bytes = ms.ToArray();

    var expectedInner = (byte) (0x12 ^ 0x34);
    var expectedOuter = (byte) ((4 + 0xFF + 0xFF + expectedInner + 0x12 + 0x34 + 0xAA + 0xAA) & 0xFF);
    CollectionAssert.AreEqual(
        new byte[] { expectedOuter, 4, 0xFF, 0xFF, expectedInner, 0x12, 0x34, 0xAA, 0xAA },
        bytes);
  }

  [Test]
  public async Task TestWriterEncodingSpanAndDataWriterInt64Overloads() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    IDataWriter dw = bw;
    dw.WriteInt64(-0x0102030405060708L);
    dw.WriteUInt64(0x1122334455667788UL);
    bw.WriteString(Encoding.UTF8, "hi".AsSpan());
    bw.WriteNullTerminatedString(Encoding.UTF8, "ok".AsSpan());
    bw.WriteStringWithExactCharCount(Encoding.UTF8, "xy".AsSpan(), 4);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.AreEqual(-0x0102030405060708L, br.ReadInt64());
    Assert.AreEqual(0x1122334455667788UL, br.ReadUInt64());
    Assert.AreEqual("hi", br.ReadString(Encoding.UTF8, 2));
    Assert.AreEqual("ok", br.ReadNullTerminatedString(Encoding.UTF8));
    Assert.AreEqual("xy", br.ReadString(Encoding.UTF8, 4));
  }

  [Test]
  public void TestBytesPerUnitNonDivisibleWriteThrows() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    var target = bw.CreateLabel();
    bw.WritePointerToLabel(IntegerType.UInt32, target, bytesPerUnit: 4);
    bw.WriteByte(0x11);
    bw.MarkLabel(target);

    using var ms = new MemoryStream();
    Assert.Throws<Asserts.AssertionException>(() => bw.CompleteAndCopyTo(ms));
  }

  [Test]
  public async Task TestReDeferWhileEmittingAndNestedScopesAndSharedContainerScope() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushTrackedContainerScope();
    bw.PushDeferredScope("q");

    // Nested MarkStartOfMember without an intervening PushContainerScope
    bw.MarkStartOfMember("Outer");
    bw.MarkStartOfMember("Inner");
    bw.WriteByte(0x11);
    bw.MarkEndOfMember();
    bw.MarkEndOfMember();

    bw.WritePointerToMemberRelativeToScope(IntegerType.Byte, "Outer.Inner");

    // Re-defer into the same emitting queue during PopAndEmitDeferredScope
    bw.DeferTo("q", w => {
      w.WriteByte(0x22);
      w.DeferTo("q", w2 => w2.WriteByte(0x33));
    });

    // Shared object whose container starts with PushContainerScope() directly
    var sharedObj = new object();
    if (bw.TryBeginSharedWrite(sharedObj, out var sharedHandle)) {
      bw.BeginSharedWrite(sharedHandle);
      bw.PushTrackedContainerScope();
      bw.MarkStartOfMember("SharedField");
      bw.WriteByte(0x44);
      bw.MarkEndOfMember();
      bw.PopContainerScope();
      bw.EndSharedWrite(sharedHandle);
    }

    bw.MarkSharedMember("SharedAlias", sharedHandle);
    bw.WritePointerToMemberRelativeToScope(
        IntegerType.Byte,
        "SharedAlias.SharedField");

    bw.PopAndEmitDeferredScope("q");
    bw.PopContainerScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 0x11, 0x00, 0x44, 0x02, 0x22, 0x33 }, bytes);
  }

  [Test]
  public async Task TestDeferToWithStatePreservesScopeEndiannessAndOrder() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushDeferredScope("Payloads");

    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "Child.Val");

    bw.MarkStartOfMember("Child");
    bw.PushContainerEndianness(Endianness.BigEndian);
    bw.DeferTo(
        "Payloads",
        state: 0x1234,
        static (w, value) => {
          w.MarkStartOfMember("Val");
          w.WriteUInt16((ushort) value);
          w.MarkEndOfMember();
        });
    bw.PopEndianness();
    bw.MarkEndOfMember();

    bw.PopAndEmitDeferredScope("Payloads");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(
        new byte[] { 4, 0, 0, 0, 0x12, 0x34 },
        bytes);
  }

  [Test]
  public async Task TestUntrackedScopeIgnoresNestedMembersWhileTrackedMemberResolvesPointers() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushTrackedContainerScope();

    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "TrackedChild.Value");

    // Untracked child container + untracked member should remain a no-op.
    bw.MarkStartOfMember("UntrackedLeaf");
    bw.PushContainerScope();
    bw.MarkStartOfMember("Value");
    bw.WriteUInt16(0x1122);
    bw.MarkEndOfMember();
    bw.PopContainerScope();
    bw.MarkEndOfMember();

    // Targeted child member tracking cascades one level into TrackedChild.
    bw.MarkStartOfTrackedMember("TrackedChild");
    bw.PushContainerScope();
    bw.MarkStartOfMember("Value");
    bw.WriteUInt16(0x3344);
    bw.MarkEndOfMember();
    bw.PopContainerScope();
    bw.MarkEndOfTrackedMember();

    bw.PopContainerScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(
        new byte[] { 6, 0, 0, 0, 0x22, 0x11, 0x44, 0x33 },
        bytes);
  }

  [Test]
  public async Task TestCascadingTrackedScopeAndTypedDeferToResolvesPointers() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushTrackedContainerScope(cascadeToChildren: true);
    bw.PushDeferredScope("Data");

    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "Child.Payload");

    bw.MarkStartOfMember("Child");
    bw.PushContainerScope();
    bw.DeferTo(
        "Data",
        (ushort) 0xABCD,
        static (_bw, state) => {
          _bw.MarkStartOfMember("Payload");
          _bw.WriteUInt16(state);
          _bw.MarkEndOfMember();
        });
    bw.PopContainerScope();
    bw.MarkEndOfMember();

    bw.PopAndEmitDeferredScope("Data");
    bw.PopContainerScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(
        new byte[] { 4, 0, 0, 0, 0xCD, 0xAB },
        bytes);
  }

  [Test]
  public async Task TestForwardNestedMemberPathThroughUntrackedLeafContainerResolvesPointer() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushTrackedContainerScope();

    bw.MarkStartOfMember("Header");
    bw.PushTrackedContainerScope();
    bw.WritePointerToMemberRelativeToScope(
        IntegerType.UInt32,
        "Chunk.Entry.Data",
        1);
    bw.PopContainerScope();
    bw.MarkEndOfMember();

    bw.MarkStartOfMember("Chunk");
    bw.PushTrackedContainerScope();
    bw.MarkStartOfMember("Prefix");
    bw.WriteByte(0x11);
    bw.MarkEndOfMember();

    // Unrelated leaf sibling before Entry stays untracked.
    bw.MarkStartOfMember("OtherLeaf");
    bw.PushContainerScope();
    bw.MarkStartOfMember("Dummy");
    bw.WriteByte(0x22);
    bw.MarkEndOfMember();
    bw.PopContainerScope();
    bw.MarkEndOfMember();

    // Target path passes through untracked Chunk.Entry into untracked leaf Entry.Data.
    bw.MarkStartOfMember("Entry");
    bw.PushContainerScope();
    bw.MarkStartOfMember("Tag");
    bw.WriteByte(0x33);
    bw.MarkEndOfMember();
    bw.MarkStartOfMember("Data");
    bw.WriteUInt16(0x5544);
    bw.MarkEndOfMember();
    bw.PopContainerScope();
    bw.MarkEndOfMember();

    bw.PopContainerScope();
    bw.MarkEndOfMember();

    bw.PopContainerScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // Offset 0..4: ptr to Data (= 7)
    // Offset 4: Prefix (0x11), 5: Dummy (0x22), 6: Tag (0x33), 7..9: Data (0x44, 0x55)
    CollectionAssert.AreEqual(
        new byte[] { 7, 0, 0, 0, 0x11, 0x22, 0x33, 0x44, 0x55 },
        bytes);
  }

  [Test]
  public async Task TestWriterRelativeLabelQueueAndSizeFixupsAndUnemittedQueueThrows() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteSizeOfStream(IntegerType.UInt32);
    bw.WriteUInt32(0xAAAAAAAAu); // prefix = 8 bytes total before BasePositionScope

    bw.PushBasePositionScope();
    bw.PushDeferredScope("Q");
    bw.WriteSizeOfBasePositionScope(IntegerType.UInt16);

    var targetLabel = bw.CreateLabel();
    bw.WritePointerToLabelRelativeToSelf(IntegerType.Int16, targetLabel);
    bw.MarkStartOfMember("Anchor");
    bw.WriteByte(0x11);
    bw.MarkEndOfMember();

    bw.WritePointerToLabelRelativeToMember(IntegerType.UInt16, targetLabel, "Anchor");
    bw.WritePointerToLabelRelativeToDeferred(IntegerType.UInt16, targetLabel, "Q");
    bw.WritePointerToMemberRelativeToDeferred(IntegerType.UInt16, "QueuedTarget", 0, "Q");

    bw.DeferTo("Q", qBw => {
      qBw.WriteByte(0x77);
      qBw.MarkLabel(targetLabel);
      qBw.MarkStartOfMember("QueuedTarget");
      qBw.WriteByte(0x88);
      qBw.MarkEndOfMember();
    });
    bw.PopAndEmitDeferredScope("Q");
    bw.PopBasePositionScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);

    Assert.AreEqual((uint) bytes.Length, br.ReadUInt32());
    Assert.AreEqual(0xAAAAAAAAu, br.ReadUInt32());
    Assert.AreEqual((ushort) (bytes.Length - 8), br.ReadUInt16());

    var relSelf = br.ReadInt16();
    Assert.AreEqual(0x11, br.ReadByte()); // Anchor at abs 12
    var relAnchor = br.ReadUInt16();
    var relQueueLabel = br.ReadUInt16();
    var relQueueTarget = br.ReadUInt16();
    Assert.AreEqual(0x77, br.ReadByte()); // queue start at abs 19
    var labelPos = br.Position;           // targetLabel & QueuedTarget at abs 20
    Assert.AreEqual(0x88, br.ReadByte());
    Assert.True(br.Eof);

    Assert.AreEqual(labelPos - 10, relSelf);       // 20 - 10 = 10
    Assert.AreEqual(labelPos - 12, relAnchor);     // 20 - 12 = 8
    Assert.AreEqual(labelPos - 19, relQueueLabel); // 20 - 19 = 1
    Assert.AreEqual(labelPos - 19, relQueueTarget);

    // Unemitted queue throws on completion via AssertAllQueuesEmitted
    var badBw = new SchemaBinaryWriter(Endianness.LittleEndian);
    badBw.PushDeferredScope("Leaked");
    badBw.DeferTo("Leaked", w => w.WriteByte(1));
    Assert.Throws<InvalidOperationException>(() => _ = badBw.ToArray());
  }

  [Test]
  public async Task TestNestedTrackedMemberAcrossUntrackedScopesAndAliasLabel() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    var sharedLabel = bw.CreateLabel();
    var endLabel = bw.CreateLabel();

    bw.WritePointerToLabel(IntegerType.UInt32, sharedLabel);
    bw.WriteComputedFixupRelativeToScope(
        IntegerType.UInt32,
        "UntrackedHolder.TrackedInner.Payload",
        0,
        span => System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(span) + 100);

    // Begin in tracked root, push an untracked container scope, then use
    // MarkStartOfTrackedMember + inner MarkStartOfTrackedMember + nested untracked/tracked push.
    bw.PushContainerScope(); // depth 1: untracked!
    bw.MarkStartOfTrackedMember("UntrackedHolder"); // started=false, cascadeTrackDepth_=1

    bw.PushContainerScope(); // depth 2: tracked because cascadeTrackDepth_ == 1
    bw.MarkStartOfTrackedMember("TrackedInner"); // started=true! cascadeTrackDepth_=2
    bw.MarkStartOfMember("Payload");
    bw.WriteUInt16(0x1234);
    bw.MarkEndOfMember();
    bw.MarkEndOfTrackedMember(); // ends TrackedInner!
    bw.PopContainerScope();

    bw.MarkEndOfTrackedMember(); // must NOT fail or corrupt sibling scopes; ends UntrackedHolder
    bw.PopContainerScope();

    Assert.IsTrue(bw.TryBeginSharedWrite("shared-instance", out var sharedHandle));
    bw.BeginSharedWrite(sharedHandle);
    bw.AliasLabelToSharedStart(sharedLabel, sharedHandle);
    bw.WriteByte(0xAB);
    bw.EndSharedWrite(sharedHandle);
    bw.MarkLabel(endLabel);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var ptrToShared = br.ReadUInt32();
    var computed = br.ReadUInt32();
    Assert.AreEqual(0x1234, br.ReadUInt16());
    var sharedPos = br.Position;
    Assert.AreEqual(0xAB, br.ReadByte());
    Assert.True(br.Eof);

    Assert.AreEqual(sharedPos, ptrToShared);
    Assert.AreEqual((uint) (0x1234 + 100), computed);
  }

  [Test]
  public void TestTransformWriteReentrancyPendingDepthDisposeAndAsyncValidation() {
    // Nested transforms + pendingUntrackedPushDepth_ isolation + recursive transform use + Dispose() unwind
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    // Push an untracked container scope before context_ is created so pendingUntrackedPushDepth_ == 1.
    bw.PushContainerScope();
    Assert.IsFalse(bw.IsCurrentScopeTracked);

    bw.ScopedWrite(
        (input, output) => {
          // Reentrantly start a nested transform while outer EndTransformWrite runs:
          bw.BeginTransformWrite();
          bw.WriteByte(0x55);
          bw.EndTransformWrite((nestedIn, nestedOut) => {
            var dst = nestedOut.GetSpan(nestedIn.Length + 1);
            dst[0] = 0xAA;
            nestedIn.CopyTo(dst.Slice(1));
            nestedOut.Advance(nestedIn.Length + 1);
          });

          var span = output.GetSpan(input.Length + 1);
          input.CopyTo(span);
          span[input.Length] = 0xEE;
          output.Advance(input.Length + 1);
        },
        () => {
          // Inside ScopedWrite, parent pendingUntrackedPushDepth_ must start at 0 (tracked root).
          Assert.IsTrue(bw.IsCurrentScopeTracked);
          bw.PushContainerScope(); // nested child push inside transform
          Assert.IsFalse(bw.IsCurrentScopeTracked);
          bw.WriteByte(0x11);
          bw.PopContainerScope();
        });

    // Parent pendingUntrackedPushDepth_ must be restored to 1 (untracked)!
    Assert.IsFalse(bw.IsCurrentScopeTracked);
    bw.PopContainerScope();
    Assert.IsTrue(bw.IsCurrentScopeTracked);

    var bytes = bw.ToArray();
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0x55, 0x11, 0xEE }, bytes);

    // CompleteAndCopyToAsync guards null / read-only stream synchronously before resolving/writing
    var bw2 = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw2.WriteByte(1);
    Assert.Throws<ArgumentNullException>(() => _ = bw2.CompleteAndCopyToAsync((Stream) null!));
    using var readOnly = new MemoryStream([1, 2], writable: false);
    Assert.Throws<ArgumentException>(() => _ = bw2.CompleteAndCopyToAsync(readOnly));
    bw2.Dispose();

    // ScopedWrite(Stream, Action) rejects non-writable stream & isolates pendingUntrackedPushDepth_
    using var roStream = new MemoryStream([], writable: false);
    var bw3 = new SchemaBinaryWriter(Endianness.LittleEndian);
    Assert.Throws<ArgumentException>(() => bw3.ScopedWrite(roStream, () => { }));
    bw3.BeginTransformWrite();
    bw3.BeginTransformWrite();
    // Disposing while two transforms remain active must unwind and release cleanly without throwing.
    Assert.DoesNotThrow(() => bw3.Dispose());
  }

  private enum ManualLabelKey {
    BodyStart = 1,
    Tail = 2,
  }

  private enum ManualDeferredKey {
    Strings = 10,
    EmptySec = 11,
  }

  [Test]
  public async Task TestNamedLabelsAndDeferredPointersAndAlignedPopAndEmit() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushBasePositionScope();
    bw.PushDeferredScope(ManualDeferredKey.Strings);
    bw.PushDeferredScope(ManualDeferredKey.EmptySec);

    // 0..1: Pointer to named label (string key)
    bw.WritePointerToLabel(IntegerType.UInt16, "body");
    // 2..3: Pointer to enum label, OrNull when unmarked -> sentinel -1
    bw.WritePointerToLabelOrNull(IntegerType.Int16, ManualLabelKey.Tail, nullValue: -1);
    // 4..5: Pointer to non-empty aligned deferred section, relative to "anchor" label
    bw.WritePointerToDeferredRelativeToLabel(
        IntegerType.UInt16,
        SchemaKey.From(ManualDeferredKey.Strings),
        SchemaKey.From("anchor"));
    // 6..7: Pointer to empty aligned deferred section with nullWhenEmpty -> sentinel 0xFFFF
    bw.WritePointerToDeferredOrNull(
        IntegerType.UInt16,
        ManualDeferredKey.EmptySec,
        nullWhenEmpty: true,
        nullValue: 0xFFFF);
    // 8..9: Pointer to "body" relative to ManualDeferredKey.Strings
    bw.WritePointerToLabelRelativeToDeferred(
        IntegerType.Int16,
        SchemaKey.From("body"),
        SchemaKey.From(ManualDeferredKey.Strings),
        pointerOrigin: 2);

    bw.MarkLabel("anchor"); // pos 10
    bw.WriteByte(0x11);     // pos 10..11

    bw.DeferTo(ManualDeferredKey.Strings, dBw => dBw.WriteByte(0x7A));

    // Empty deferred block with Align = 16 must emit 0 padding and 0 bytes!
    bw.PopAndEmitDeferredScope(ManualDeferredKey.EmptySec, align: 16);
    Assert.AreEqual(11, bw.GetAbsolutePosition());

    // Non-empty deferred block with Align = 16 aligns to pos 16 BEFORE StartLabel, then writes 0x7A at pos 16..17.
    bw.PopAndEmitDeferredScope(ManualDeferredKey.Strings, align: 16);

    bw.MarkLabel("body"); // pos 17
    bw.WriteByte(0x22);

    // Post-emit pointer to already-emitted deferred block!
    bw.WritePointerToDeferred(IntegerType.UInt16, ManualDeferredKey.Strings);
    bw.PopBasePositionScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);

    Assert.AreEqual(17, br.ReadUInt16());     // "body" = 17
    Assert.AreEqual(-1, br.ReadInt16());       // unmarked Tail -> nullValue -1
    Assert.AreEqual(6, br.ReadUInt16());       // Strings (16) - anchor (10) = 6
    Assert.AreEqual(0xFFFF, br.ReadUInt16());  // EmptySec with nullWhenEmpty -> 0xFFFF
    Assert.AreEqual(3, br.ReadInt16());        // (17 - 16) + pointerOrigin(2) = 3
    Assert.AreEqual(0x11, br.ReadByte());      // pos 10
    br.Align(16);
    Assert.AreEqual(0x7A, br.ReadByte());      // pos 16
    Assert.AreEqual(0x22, br.ReadByte());      // pos 17
    Assert.AreEqual(16, br.ReadUInt16());      // post-emit Strings = 16
    Assert.True(br.Eof);

    // Duplicate label mark throws InvalidOperationException
    var dupBw = new SchemaBinaryWriter(Endianness.LittleEndian);
    dupBw.MarkLabel("dup");
    Assert.Throws<InvalidOperationException>(() => dupBw.MarkLabel("dup"));
  }

  [Test]
  public async Task TestNestedScopedWriteFailureDoesNotCorruptOuterTransformStack() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    var outerRan = false;

    Assert.Throws<InvalidOperationException>(() => {
      bw.ScopedWrite(
          (src, dst) => {
            var span = dst.GetSpan(src.Length);
            src.CopyTo(span);
            dst.Advance(src.Length);
          },
          () => {
            outerRan = true;
            bw.WriteUInt16(0x1234);
            bw.ScopedWrite(
                (src, dst) => {
                  var span = dst.GetSpan(src.Length);
                  src.CopyTo(span);
                  dst.Advance(src.Length);
                },
                () => {
                  bw.WritePointerToLabel(IntegerType.UInt32, "UnresolvedInnerLabel");
                });
          });
    });

    Assert.IsTrue(outerRan);
    // Outer writer recovered cleanly back to root stream and remains usable.
    bw.WriteUInt32(0xCAFEBABEu);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 0xBE, 0xBA, 0xFE, 0xCA }, bytes);
  }

  [Test]
  public async Task TestRelativeLabelAndDeferredPointerOverloadsAndClose() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushBasePositionScope();
    bw.PushDeferredScope("S1");
    bw.PushDeferredScope("S2");
    bw.PushDeferredScope("Empty");

    var endLabel = bw.CreateLabel();
    bw.WritePointerToLabelOrNullRelativeToSelf(IntegerType.Int16, SchemaKey.From("missing"), nullValue: -2);
    bw.WritePointerToLabelRelativeToLabel(IntegerType.UInt16, endLabel, SchemaKey.From("baseLbl"));
    bw.WritePointerToLabelOrNullRelativeToLabel(IntegerType.Int16, SchemaKey.From("missing"), SchemaKey.From("baseLbl"), nullValue: -3);
    bw.WritePointerToDeferredRelativeToSelf(IntegerType.Int16, SchemaKey.From("S1"));
    bw.WritePointerToDeferredOrNullRelativeToSelf(IntegerType.Int16, SchemaKey.From("Empty"), nullWhenEmpty: true, nullValue: -4);
    bw.WritePointerToDeferredRelativeToMember(IntegerType.Int16, SchemaKey.From("S1"), "anchor");
    bw.WritePointerToDeferredOrNullRelativeToMember(IntegerType.Int16, SchemaKey.From("Empty"), "anchor", nullWhenEmpty: true, nullValue: -5);
    bw.WritePointerToDeferredRelativeToDeferred(IntegerType.Int16, SchemaKey.From("S2"), SchemaKey.From("S1"));
    bw.WritePointerToDeferredOrNullRelativeToDeferred(IntegerType.Int16, SchemaKey.From("Empty"), SchemaKey.From("S1"), nullWhenEmpty: true, nullValue: -6);
    bw.WritePointerToDeferredOrNullRelativeToLabel(IntegerType.Int16, SchemaKey.From("Empty"), SchemaKey.From("baseLbl"), nullWhenEmpty: true, nullValue: -7);

    bw.MarkLabel("baseLbl"); // pos 20
    bw.MarkStartOfMember("anchor"); // pos 20
    bw.MarkStartOfElement(0);
    bw.WriteByte(0x55);
    bw.MarkEndOfMember();

    bw.DeferTo("S1", d => d.WriteByte(0xAA));
    bw.DeferTo("S2", d => d.WriteByte(0xBB));
    bw.PopAndEmitDeferredScope("S1");
    bw.PopAndEmitDeferredScope("S2");
    bw.PopAndEmitDeferredScope("Empty");
    bw.MarkLabel(endLabel); // pos 23
    bw.PopBasePositionScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    Assert.AreEqual(-2, br.ReadInt16());
    Assert.AreEqual(3, br.ReadUInt16());
    Assert.AreEqual(-3, br.ReadInt16());
    Assert.AreEqual(21 - 6, br.ReadInt16());
    Assert.AreEqual(-4, br.ReadInt16());
    Assert.AreEqual(1, br.ReadInt16());
    Assert.AreEqual(-5, br.ReadInt16());
    Assert.AreEqual(1, br.ReadInt16());
    Assert.AreEqual(-6, br.ReadInt16());
    Assert.AreEqual(-7, br.ReadInt16());
    Assert.AreEqual(0x55, br.ReadByte());
    Assert.AreEqual(0xAA, br.ReadByte());
    Assert.AreEqual(0xBB, br.ReadByte());
    Assert.IsTrue(br.Eof);

    using var tempClose = new SchemaBinaryWriter(Endianness.LittleEndian);
    tempClose.WriteByte(1);
    tempClose.Close();
  }
}
