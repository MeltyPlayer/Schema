using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.io;
using schema.util.asserts;
using schema.util.streams;


namespace schema.util.data;

public class DelayedContentOutputStreamTests {
  [Test]
  public void TestEmptyStream() {
    var impl = new DelayedContentOutputStream(null);
    var actualBytes = ToBytes_(impl);
    Assert.AreEqual(0, actualBytes.Length);
  }

  [Test]
  public void TestEmptySynchronousStream() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteBytes(Array.Empty<byte>());

    var actualBytes = ToBytes_(impl);
    Assert.AreEqual(0, actualBytes.Length);
  }

  [Test]
  public void TestWriteIndividual() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteByte(1);
    impl.WriteByte(2);
    impl.WriteByte(3);

    var actualBytes = ToBytes_(impl);
    AssertSequence_([1, 2, 3], actualBytes);
  }

  [Test]
  public void TestWriteArrays() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteBytes([1, 2]);
    impl.WriteBytes([3, 4]);
    impl.WriteBytes([5, 6]);

    var actualBytes = ToBytes_(impl);
    AssertSequence_([1, 2, 3, 4, 5, 6], actualBytes);
  }

  [Test]
  public void TestPosition() {
    var impl = new DelayedContentOutputStream(null);

    var pos1 = impl.Position;
    var patch1 = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);
    impl.PatchIntegerSlot(patch1, pos1);

    impl.WriteByte(1);
    impl.WriteBytes([2, 3]);

    var pos2 = impl.Position;
    var patch2 = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);
    impl.PatchIntegerSlot(patch2, pos2);

    impl.WriteBytes([4, 5, 6, 7]);

    var pos3 = impl.Position;
    var patch3 = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);
    impl.PatchIntegerSlot(patch3, pos3);

    impl.WriteByte(8);
    impl.WriteBytes([9, 10]);

    var pos4 = impl.Position;
    var patch4 = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);
    impl.PatchIntegerSlot(patch4, pos4);

    var actualBytes = ToBytes_(impl);
    AssertSequence_([0, 1, 2, 3, 4, 4, 5, 6, 7, 9, 8, 9, 10, 13],
                    actualBytes);
  }

  [Test]
  public void TestForwardPatchAtTotalLength() {
    var impl = new DelayedContentOutputStream(null);

    var lengthPatch = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);

    impl.WriteByte(1);
    impl.WriteBytes([2, 3]);
    impl.WriteBytes([4, 5]);
    impl.WriteBytes([6, 7]);
    impl.WriteByte(8);
    impl.WriteBytes([9, 10]);

    impl.PatchIntegerSlot(lengthPatch, impl.Position);

    var actualBytes = ToBytes_(impl);
    AssertSequence_([11, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10],
                    actualBytes);
  }

  [Test]
  public void TestPatchEndiannessAndInt24AcrossChunks() {
    var impl = new DelayedContentOutputStream(Endianness.BigEndian);
    var bigUInt32Patch = impl.ReserveIntegerSlot(
        SchemaIntegerType.UInt32,
        impl.IsOppositeEndiannessOfSystem);
    var bigUInt24Patch = impl.ReserveIntegerSlot(
        SchemaIntegerType.UInt24,
        impl.IsOppositeEndiannessOfSystem);

    var payload = new byte[5000];
    impl.WriteBytes(payload);

    impl.PatchIntegerSlot(bigUInt32Patch, 0x01020304);
    impl.PatchIntegerSlot(bigUInt24Patch, 0xABCDEF);

    var actualBytes = ToBytes_(impl);
    Assert.AreEqual(4 + 3 + 5000, actualBytes.Length);
    AssertSequence_(
        new byte[] { 0x01, 0x02, 0x03, 0x04, 0xAB, 0xCD, 0xEF },
        actualBytes.Take(7));
  }

  [Test]
  public async Task TestAlignWithNonZeroInitialStreamPositionAndAsyncCopy() {
    var impl = new DelayedContentOutputStream(null);
    var totalLengthPatch = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);

    impl.WriteByte(0x11);
    impl.Align(4);

    impl.WriteByte((byte) impl.Position);
    impl.WriteByte(0x22);
    impl.WriteByte(0x33);

    impl.PatchIntegerSlot(totalLengthPatch, impl.Position);

    using var memoryStream = new MemoryStream();
    memoryStream.Write([0xAA, 0xBB, 0xCC]);
    await impl.CompleteAndCopyToAsync(memoryStream);

    var bytes = memoryStream.ToArray();
    // 3 prefix bytes + 1 totalLength (7) + 1 byte (0x11) + 2 align bytes (to rel offset 4)
    // + 1 alignedPos (4) + 2 bytes (0x22, 0x33) = 10 bytes
    AssertSequence_(new byte[] {
        0xAA, 0xBB, 0xCC,
        7,
        0x11, 0, 0,
        4, 0x22, 0x33,
    }, bytes);
  }

  [Test]
  public void TestWriteLargeAndMixedBufferGrowth() {
    var impl = new DelayedContentOutputStream(null);
    var expected = new byte[12000];
    for (var i = 0; i < expected.Length; ++i) {
      expected[i] = (byte) (i * 31 + 7);
    }

    // Mix single-byte writes and span writes across multiple 4096+ chunks.
    for (var i = 0; i < 300; ++i) {
      impl.WriteByte(expected[i]);
    }
    impl.WriteBytes(expected.AsSpan(300, 4500));
    impl.WriteBytes(expected.AsSpan(4800, 7200));

    var actualBytes = ToBytes_(impl);
    AssertSequence_(expected, actualBytes);
  }

  [Test]
  public void TestScopedWriteMeasuresNestedAndAlignedLengths() {
    var impl = new DelayedContentOutputStream(null);
    var totalLengthPatch = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);

    var outerLen = impl.ScopedWrite(() => {
      var outerLenPatch = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);
      var outerStart = impl.Position - 1; // offset 1
      impl.WriteByte((byte) outerStart);

      var innerStart = impl.Position;
      var innerLen = impl.ScopedWrite(() => {
        var innerLenPatch = impl.ReserveIntegerSlot(SchemaIntegerType.Byte, false);
        impl.WriteByte((byte) (impl.Position - innerStart));
        impl.WriteByte(0xAB);
        impl.PatchIntegerSlot(innerLenPatch, impl.Position - innerStart);
      });

      impl.Align(4);
      impl.WriteByte((byte) innerLen);
      impl.PatchIntegerSlot(outerLenPatch, impl.Position - outerStart);
    });

    impl.WriteByte((byte) outerLen);
    impl.PatchIntegerSlot(totalLengthPatch, impl.Position);

    var actualBytes = ToBytes_(impl);
    AssertSequence_(
        new byte[] {
            10,          // total length
            8, 1,        // outerLen=8, outerStart=1
            3, 1, 0xAB,  // innerLen=3, posInInner=1, 0xAB
            0, 0,        // Align(4) from abs pos 6 -> 8
            3,           // returned innerLen=3
            8,           // returned outerLen=8
        },
        actualBytes);
  }

  [Test]
  public void TestScopedWriteExceptionAndCompleteSucceeds() {
    var impl = new DelayedContentOutputStream(null);
    Assert.Throws<InvalidOperationException>(() => impl.ScopedWrite(() => {
      impl.WriteByte(1);
      throw new InvalidOperationException("boom");
    }));

    impl.WriteByte(2);
    var bytes = ToBytes_(impl);
    AssertSequence_(new byte[] { 1, 2 }, bytes);
  }

  [Test]
  public void TestPatchAfterCompleteOverflowAndInvalidFlipSizes() {
    var stream = new DelayedContentOutputStream(Endianness.LittleEndian);
    var bytePatch = stream.ReserveIntegerSlot(SchemaIntegerType.Byte, false);
    Assert.Throws<OverflowException>(() => stream.PatchIntegerSlot(bytePatch, 300));
    Assert.Throws<OverflowException>(() => stream.PatchIntegerSlot(bytePatch, -1));
    stream.PatchIntegerSlot(bytePatch, 42);

    Assert.Throws<ArgumentOutOfRangeException>(() => stream.WriteBytesAndFlip([1, 2], 0));
    if (BitConverter.IsLittleEndian) {
      var beStream = new DelayedContentOutputStream(Endianness.BigEndian);
      Assert.Throws<ArgumentException>(() => beStream.WriteBytesAndFlip([1, 2, 3], 2));
    }

    _ = ToBytes_(stream);
    Assert.Throws<Asserts.AssertionException>(() => stream.PatchIntegerSlot(bytePatch, 1));
  }

  private static byte[] ToBytes_(DelayedContentOutputStream stream) {
    using var memoryStream = new MemoryStream();
    stream.CompleteAndCopyTo(new WritableStream(memoryStream));
    return memoryStream.ToArray();
  }

  private static void AssertSequence_<TEnumerable>(
      TEnumerable enumerableA,
      TEnumerable enumerableB) where TEnumerable : IEnumerable {
    var enumeratorA = enumerableA.GetEnumerator();
    var enumeratorB = enumerableB.GetEnumerator();

    var hasA = enumeratorA.MoveNext();
    var hasB = enumeratorB.MoveNext();

    var index = 0;
    while (hasA && hasB) {
      var currentA = enumeratorA.Current;
      var currentB = enumeratorB.Current;

      if (!object.Equals(currentA, currentB)) {
        Asserts.Fail(
            $"Expected {currentA} to equal {currentB} at index ${index}.");
      }

      index++;

      hasA = enumeratorA.MoveNext();
      hasB = enumeratorB.MoveNext();
    }

    Asserts.True(!hasA && !hasB,
                 "Expected enumerables to be equal:\n" +
                 $"  A: {ConvertSequenceToString_(enumerableA)}\n" +
                 $"  B: {ConvertSequenceToString_(enumerableB)}");
  }

  private static string ConvertSequenceToString_(IEnumerable enumerable) {
    var str = new StringBuilder();
    foreach (var value in enumerable) {
      if (str.Length > 0) {
        str.Append(", ");
      }

      str.Append(value);
    }

    return str.ToString();
  }
}