using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.testing;


namespace schema.binary.writer;

public sealed class SchemaBinaryWriterContextTests {
  [Test]
  public async Task TestPushAddAndPopSectionPreservesScopeEndiannessAndOrder() {
    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.PushQueueScope("Strings");
    bw.PushQueueScope("Payloads");

    // Emit pointer at root to nested member "Child.Label"
    bw.WritePointerToMemberRelativeToScope(
        SchemaIntegerType.UINT32,
        "Child.Label");

    bw.MarkStartOfMember("Child");
    bw.PushContainerEndianness(Endianness.BigEndian);
    // Child adds to "Payloads"; inside Payloads, SubChild cascades into "Strings"
    bw.DeferToQueue("Payloads", _bw => {
      _bw.PushContainerEndianness(Endianness.LittleEndian);
      // Should use LittleEndian (Child's CONTAINER overridden by SubChild's CONTAINER)
      _bw.WriteUInt16(0x1122);
      _bw.DeferToQueue("Strings", __bw => {
        __bw.WriteUInt16(0x3344);
      });
      _bw.PopEndianness();
    });
    bw.DeferToQueue("Strings", _bw => {
      _bw.MarkStartOfMember("Label");
      // Uses Child's CONTAINER BigEndian (even though Payloads ran LittleEndian)
      _bw.WriteUInt16(0x5566);
      _bw.MarkEndOfMember();
    });
    bw.PopEndianness();
    bw.MarkEndOfMember();

    bw.PopAndEmitQueueScope("Payloads");
    bw.PopAndEmitQueueScope("Strings");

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
    bw.PushQueueScope("Strings");

    bw.WritePointerToMemberRelativeToScope(SchemaIntegerType.UINT16, "Shared");

    for (var i = 0; i < 2; ++i) {
      var val = (byte) (0xA0 + i);
      bw.PushMemberScope();
      bw.WritePointerToMemberRelativeToScope(SchemaIntegerType.BYTE, "Item");
      bw.WritePointerToMemberRelativeToScope(
          SchemaIntegerType.BYTE,
          "Shared",
          parentScopeHops: 1);
      bw.DeferToQueue("Strings", _bw => {
        _bw.MarkStartOfMember("Item");
        _bw.WriteByte(val);
        _bw.MarkEndOfMember();
      });
      bw.PopMemberScope();
    }

    bw.MarkStartOfMember("Shared");
    bw.WriteByte(0xFF);
    bw.MarkEndOfMember();

    bw.PopAndEmitQueueScope("Strings");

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
    bw.PushQueueScope("Data");
    bw.DeferToQueue("Data", _bw => _bw.WriteByte(1));

    // Inner scope shadows "Data"
    bw.PushQueueScope("Data");
    bw.DeferToQueue("Data", _bw => _bw.WriteByte(2));
    bw.PopAndEmitQueueScope("Data");

    bw.DeferToQueue("Data", _bw => _bw.WriteByte(3));
    bw.PopAndEmitQueueScope("Data");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 2, 1, 3 }, bytes);
  }

  [Test]
  public void TestUnemittedSectionThrowsInvalidOperationOnCompleteWithoutDeadlock() {
    var bw = new SchemaBinaryWriter();
    bw.WritePointerToMemberRelativeToScope(
        SchemaIntegerType.UINT32,
        "MissingTarget");
    bw.DeferToQueue("Unemitted", _bw => {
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
        SchemaIntegerType.UINT32,
        "NeverWrittenMember");

    using var ms = new MemoryStream();
    var ex = Assert.Throws<InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("NeverWrittenMember", ex!.Message);
  }

  [Test]
  public void TestLocalSpaceActsAsSectionLeafBoundary() {
    var bw = new SchemaBinaryWriter();
    bw.PushQueueScope("Strings");

    bw.PushPositionScope();
    // Adding inside a new local space cannot escape to outer "Strings"!
    bw.DeferToQueue("Strings", _bw => _bw.WriteByte(0x42));
    bw.PopPositionScope();

    bw.PopAndEmitQueueScope("Strings");

    using var ms = new MemoryStream();
    var ex = Assert.Throws<InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("Strings", ex!.Message);
  }

  [Test]
  public async Task TestScopedWriteSharesWriteContextAndWritesToEmittingWriter() {
    var bw = new SchemaBinaryWriter();
    bw.PushQueueScope("Tail");

    var subSizePatch = bw.ReservePatch(SchemaIntegerType.BYTE);
    var subSize = bw.ScopedWrite(() => {
      bw.WriteByte(0x11);
      bw.DeferToQueue("Tail", _bw => _bw.WriteByte(0x22));
    });
    bw.ResolvePatch(subSizePatch, subSize);

    bw.PopAndEmitQueueScope("Tail");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // ScopedWrite only measured 0x11 (length 1); 0x22 wrote to outer Tail!
    CollectionAssert.AreEqual(new byte[] { 1, 0x11, 0x22 }, bytes);
  }
}
