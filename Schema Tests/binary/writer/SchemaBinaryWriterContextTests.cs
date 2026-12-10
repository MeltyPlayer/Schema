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
    bw.PushSectionScope("Strings");
    bw.PushSectionScope("Payloads");

    // Emit pointer at root to nested member "Child.Label"
    bw.WriteUInt32Delayed(
        bw.GetPointerToMemberRelativeToScope("Child.Label")
          .ContinueWith(t => (uint) t.Result));

    bw.MarkStartOfMember("Child");
    bw.PushContainerEndianness(Endianness.BigEndian);
    // Child adds to "Payloads"; inside Payloads, SubChild cascades into "Strings"
    bw.AddToSection("Payloads", _bw => {
      _bw.PushContainerEndianness(Endianness.LittleEndian);
      // Should use LittleEndian (Child's CONTAINER overridden by SubChild's CONTAINER)
      _bw.WriteUInt16(0x1122);
      _bw.AddToSection("Strings", __bw => {
        __bw.WriteUInt16(0x3344);
      });
      _bw.PopEndianness();
    });
    bw.AddToSection("Strings", _bw => {
      _bw.MarkStartOfMember("Label");
      // Uses Child's CONTAINER BigEndian (even though Payloads ran LittleEndian)
      _bw.WriteUInt16(0x5566);
      _bw.MarkEndOfMember();
    });
    bw.PopEndianness();
    bw.MarkEndOfMember();

    bw.PopAndEmitSectionScope("Payloads");
    bw.PopAndEmitSectionScope("Strings");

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
    bw.PushSectionScope("Strings");

    // Parent header value pointer at end
    bw.WriteUInt16Delayed(
        bw.GetPointerToMemberRelativeToScope("Shared")
          .ContinueWith(t => (ushort) t.Result));

    for (var i = 0; i < 2; ++i) {
      var val = (byte) (0xA0 + i);
      bw.PushMemberScope();
      bw.WriteByteDelayed(
          bw.GetPointerToMemberRelativeToScope("Item")
            .ContinueWith(t => (byte) t.Result));
      bw.WriteByteDelayed(
          bw.GetPointerToMemberRelativeToScope("Shared", parentScopeHops: 1)
            .ContinueWith(t => (byte) t.Result));
      bw.AddToSection("Strings", _bw => {
        _bw.MarkStartOfMember("Item");
        _bw.WriteByte(val);
        _bw.MarkEndOfMember();
      });
      bw.PopMemberScope();
    }

    bw.MarkStartOfMember("Shared");
    bw.WriteByte(0xFF);
    bw.MarkEndOfMember();

    bw.PopAndEmitSectionScope("Strings");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // 0..2: Shared offset = 6
    // 2..4: item0 -> Item=7, Shared=6
    // 4..6: item1 -> Item=8, Shared=6
    // 6: Shared = 0xFF
    // 7..9: Strings -> 0xA0, 0xA1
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
    bw.PushSectionScope("Data");
    bw.AddToSection("Data", _bw => _bw.WriteByte(1));

    // Inner scope shadows "Data"
    bw.PushSectionScope("Data");
    bw.AddToSection("Data", _bw => _bw.WriteByte(2));
    bw.PopAndEmitSectionScope("Data");

    bw.AddToSection("Data", _bw => _bw.WriteByte(3));
    bw.PopAndEmitSectionScope("Data");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 2, 1, 3 }, bytes);
  }

  [Test]
  public void TestUnemittedSectionThrowsInvalidOperationOnCompleteWithoutDeadlock() {
    var bw = new SchemaBinaryWriter();
    bw.WriteUInt32Delayed(
        bw.GetPointerToMemberRelativeToScope("MissingTarget")
          .ContinueWith(t => (uint) t.Result));
    bw.AddToSection("Unemitted", _bw => {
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
  public void TestLocalSpaceActsAsSectionLeafBoundary() {
    var bw = new SchemaBinaryWriter();
    bw.PushSectionScope("Strings");

    bw.PushPositionScope();
    // Adding inside a new local space cannot escape to outer "Strings"!
    bw.AddToSection("Strings", _bw => _bw.WriteByte(0x42));
    bw.PopPositionScope();

    bw.PopAndEmitSectionScope("Strings");

    using var ms = new MemoryStream();
    var ex = Assert.Throws<InvalidOperationException>(
        () => bw.CompleteAndCopyTo(ms));
    StringAssert.Contains("Strings", ex!.Message);
  }

  [Test]
  public async Task TestEnterBlockSharesWriteContextAndWritesToEmittingWriter() {
    var bw = new SchemaBinaryWriter();
    bw.PushSectionScope("Tail");

    var subSizeTcs = new TaskCompletionSource<long>();
    bw.WriteByteDelayed(subSizeTcs.Task.ContinueWith(t => (byte) t.Result));
    var subBw = bw.EnterBlock(out var subSize);
    subSize.ContinueWith(t => subSizeTcs.SetResult(t.Result),
                         TaskContinuationOptions.ExecuteSynchronously);
    subBw.WriteByte(0x11);
    subBw.AddToSection("Tail", _bw => _bw.WriteByte(0x22));

    bw.PopAndEmitSectionScope("Tail");

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // subBw only measured 0x11 (length 1); 0x22 wrote to outer Tail!
    CollectionAssert.AreEqual(new byte[] { 1, 0x11, 0x22 }, bytes);
  }
}
