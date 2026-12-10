using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using System.Linq;
using System.Text;

using schema.binary.io;
using schema.util.asserts;
using schema.util.streams;


namespace schema.util.data;

public class DelayedContentOutputStreamTests {
  [Test]
  public async Task TestEmptyStream() {
    var impl = new DelayedContentOutputStream(null);
    var actualBytes = await ToBytes_(impl);
    Assert.AreEqual(0, actualBytes.Length);
  }

  [Test]
  public async Task TestEmptySynchronousStream() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteBytes(Array.Empty<byte>());

    var actualBytes = await ToBytes_(impl);
    Assert.AreEqual(0, actualBytes.Length);
  }

  [Test]
  public async Task TestEmptyDelayedStream() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteDelayed(Task.FromResult(Array.Empty<byte>()));

    var actualBytes = await ToBytes_(impl);
    Assert.AreEqual(0, actualBytes.Length);
  }


  [Test]
  public async Task TestWriteIndividual() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteByte(1);
    impl.WriteByte(2);
    impl.WriteByte(3);

    var actualBytes = await ToBytes_(impl);
    AssertSequence_([1, 2, 3], actualBytes);
  }

  [Test]
  public async Task TestWriteArrays() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteBytes([1, 2]);
    impl.WriteBytes([3, 4]);
    impl.WriteBytes([5, 6]);

    var actualBytes = await ToBytes_(impl);
    AssertSequence_([1, 2, 3, 4, 5, 6], actualBytes);
  }

  [Test]
  public async Task TestWriteDelayed() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteDelayed(Task.FromResult(new byte[] { 1, 2 }));
    impl.WriteDelayed(Task.FromResult(new byte[] { 3, 4 }));
    impl.WriteDelayed(Task.FromResult(new byte[] { 5, 6 }));

    var actualBytes = await ToBytes_(impl);
    AssertSequence_([1, 2, 3, 4, 5, 6], actualBytes);
  }

  [Test]
  public async Task TestWriteEverything() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteByte(1);
    impl.WriteBytes([2, 3]);
    impl.WriteDelayed(Task.FromResult(new byte[] { 4, 5 }));
    impl.WriteBytes([6, 7]);
    impl.WriteByte(8);
    impl.WriteDelayed(Task.FromResult(new byte[] { 9, 10 }));

    var actualBytes = await ToBytes_(impl);
    AssertSequence_([1, 2, 3, 4, 5, 6, 7, 8, 9, 10],
                    actualBytes);
  }


  [Test]
  public async Task TestPosition() {
    var impl = new DelayedContentOutputStream(null);

    var positionTask1 = impl.GetAbsolutePosition();
    impl.WriteDelayed(
        positionTask1.ContinueWith(pos => new[] { (byte) pos.Result }),
        Task.FromResult(1L));

    impl.WriteByte(1);
    impl.WriteBytes([2, 3]);

    var positionTask2 = impl.GetAbsolutePosition();
    impl.WriteDelayed(
        positionTask2.ContinueWith(pos => new[] { (byte) pos.Result }),
        Task.FromResult(1L));

    impl.WriteDelayed(Task.FromResult(new byte[] { 4, 5 }));
    impl.WriteBytes([6, 7]);

    var positionTask3 = impl.GetAbsolutePosition();
    impl.WriteDelayed(
        positionTask3.ContinueWith(pos => new[] { (byte) pos.Result }),
        Task.FromResult(1L));

    impl.WriteByte(8);
    impl.WriteDelayed(Task.FromResult(new byte[] { 9, 10 }));

    var positionTask4 = impl.GetAbsolutePosition();
    impl.WriteDelayed(
        positionTask4.ContinueWith(pos => new[] { (byte) pos.Result }),
        Task.FromResult(1L));


    var actualBytes = await ToBytes_(impl);
    AssertSequence_([0, 1, 2, 3, 4, 4, 5, 6, 7, 9, 8, 9, 10, 13],
                    actualBytes);
  }

  [Test]
  public async Task TestLength() {
    var impl = new DelayedContentOutputStream(null);

    var lengthTask = impl.GetAbsoluteLength();
    impl.WriteDelayed(
        lengthTask.ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    impl.WriteByte(1);
    impl.WriteBytes([2, 3]);
    impl.WriteDelayed(Task.FromResult(new byte[] { 4, 5 }));
    impl.WriteBytes([6, 7]);
    impl.WriteByte(8);
    impl.WriteDelayed(Task.FromResult(new byte[] { 9, 10 }));

    var actualBytes = await ToBytes_(impl);
    AssertSequence_([11, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10],
                    actualBytes);
  }

  [Test]
  public async Task TestBlockLength() {
    var impl = new DelayedContentOutputStream(null);

    impl.WriteDelayed(
        impl.GetAbsoluteLength()
            .ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    {
      var s = impl.EnterBlock(out var lTask);
      s.WriteDelayed(
          lTask.ContinueWith(length => new[] { (byte) length.Result }),
          Task.FromResult(1L));
    }

    impl.WriteByte(29);
    impl.WriteDelayed(
        impl.GetAbsolutePosition()
            .ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    {
      var s1 = impl.EnterBlock(out _);

      var s2 = s1.EnterBlock(out _);
      s1.WriteByte(1);

      s2.WriteByte(2);
    }

    impl.WriteByte(29);
    impl.WriteDelayed(
        impl.GetAbsolutePosition()
            .ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    {
      var s = impl.EnterBlock(out var lTask);
      s.WriteDelayed(
          lTask.ContinueWith(length => new[] { (byte) length.Result }),
          Task.FromResult(1L));
      s.Align(6);
    }

    impl.WriteByte(29);
    impl.WriteDelayed(
        impl.GetAbsolutePosition()
            .ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    {
      var s = impl.EnterBlock(out var lengthTask);
      s.WriteByte(0);
      s.WriteByte(1);
      s.WriteByte(2);

      impl.WriteDelayed(
          lengthTask.ContinueWith(length => new[] { (byte) length.Result }),
          Task.FromResult(1L));
    }

    var actualBytes = await ToBytes_(impl);
    AssertSequence_(
        new[] {
            new byte[] { 18 }, // Total length
            new byte[] { 1 }, // Length of block printing out its own length
            new byte[] { 29, 3 }, // First position
            new byte[] { 2, 1 }, // Nested blocks
            new byte[] { 29, 7 }, // Second position
            new byte[] { 4, 0, 0, 0 }, // Align, not looking right
            new byte[] { 29, 13 }, // Third position
            new byte[] { 0, 1, 2, 3 }, // Final block
        }.SelectMany(x => x),
        actualBytes);
  }

  [Test]
  public async Task TestAbsoluteDelayedLength() {
    var impl = new DelayedContentOutputStream(null);

    var lengthTask = impl.GetAbsoluteLength();
    impl.WriteDelayed(
        lengthTask.ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));
    impl.WriteDelayed(
        Task.FromResult(new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }),
        Task.FromResult(3L));

    var actualBytes = await ToBytes_(impl);
    AssertSequence_([4, 0, 1, 2], actualBytes);
  }

  [Test]
  public async Task TestAlignWithNonZeroInitialStreamPosition() {
    var impl = new DelayedContentOutputStream(null);
    var totalLengthTask = impl.GetAbsoluteLength();
    impl.WriteDelayed(
        totalLengthTask.ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    impl.WriteByte(0x11);
    impl.Align(4);

    var alignedPosTask = impl.GetAbsolutePosition();
    impl.WriteDelayed(
        alignedPosTask.ContinueWith(pos => new[] { (byte) pos.Result }),
        Task.FromResult(1L));
    impl.WriteByte(0x22);
    impl.WriteByte(0x33);

    using var memoryStream = new MemoryStream();
    memoryStream.Write([0xAA, 0xBB, 0xCC]);
    await impl.CompleteAndCopyToDelayed(new WritableStream(memoryStream));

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
  public async Task TestWriteLargeAndMixedBufferGrowth() {
    var impl = new DelayedContentOutputStream(null);
    var expected = new byte[1200];
    for (var i = 0; i < expected.Length; ++i) {
      expected[i] = (byte) (i * 31 + 7);
    }

    // Mix single-byte writes and span writes across multiple 256 -> 512 -> 1024+ growths.
    for (var i = 0; i < 300; ++i) {
      impl.WriteByte(expected[i]);
    }
    impl.WriteBytes(expected.AsSpan(300, 400));
    impl.WriteBytes(expected.AsSpan(700, 500));

    var actualBytes = await ToBytes_(impl);
    AssertSequence_(expected, actualBytes);
  }

  [Test]
  public async Task TestScopedWriteMeasuresNestedAndAlignedLengths() {
    var impl = new DelayedContentOutputStream(null);
    impl.WriteDelayed(
        impl.GetAbsoluteLength()
            .ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    var outerLen = impl.ScopedWrite(() => {
      impl.WriteDelayed(
          impl.GetLengthOfSubStream()
              .ContinueWith(length => new[] { (byte) length.Result }),
          Task.FromResult(1L));
      impl.WriteDelayed(
          impl.GetStartPositionOfSubStream()
              .ContinueWith(pos => new[] { (byte) pos.Result }),
          Task.FromResult(1L));

      var innerLen = impl.ScopedWrite(() => {
        impl.WriteDelayed(
            impl.GetLengthOfSubStream()
                .ContinueWith(length => new[] { (byte) length.Result }),
            Task.FromResult(1L));
        impl.WriteDelayed(
            impl.GetPositionInSubStream()
                .ContinueWith(pos => new[] { (byte) pos.Result }),
            Task.FromResult(1L));
        impl.WriteByte(0xAB);
      });

      impl.Align(4);
      impl.WriteDelayed(
          innerLen.ContinueWith(length => new[] { (byte) length.Result }),
          Task.FromResult(1L));
    });

    impl.WriteDelayed(
        outerLen.ContinueWith(length => new[] { (byte) length.Result }),
        Task.FromResult(1L));

    // Layout (10 bytes total):
    // [0]: totalLen = 10
    // Outer ScopedWrite starts at 1:
    //   [1]: outerLen = 8
    //   [2]: outerStart = 1
    //   Inner ScopedWrite starts at 3:
    //     [3]: innerLen = 3
    //     [4]: posInInner = 1 (byte 4 - start 3)
    //     [5]: 0xAB
    //   Inner ScopedWrite ends at 6 (innerLen = 6 - 3 = 3)
    //   Align(4) pads 6 -> 8: [6]=0, [7]=0
    //   [8]: innerLen = 3 (returned Task<long> from inner ScopedWrite)
    // Outer ScopedWrite ends at 9 (outerLen = 9 - 1 = 8)
    // [9]: outerLen = 8 (returned Task<long> from outer ScopedWrite)
    var actualBytes = await ToBytes_(impl);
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
  public async Task TestScopedWriteClosesBlockEvenOnException() {
    var impl = new DelayedContentOutputStream(null);
    Assert.Throws<InvalidOperationException>(() => impl.ScopedWrite(() => {
      impl.WriteByte(1);
      throw new InvalidOperationException("boom");
    }));

    // Outer stream remains usable and closes cleanly on CompleteAndCopyToDelayed.
    impl.WriteByte(2);
    var bytes = await ToBytes_(impl);
    AssertSequence_(new byte[] { 1, 2 }, bytes);
  }


  private async Task<byte[]> ToBytes_(
      DelayedContentOutputStream subDelayedContentOutputStream) {
    using var memoryStream = new MemoryStream();
    await subDelayedContentOutputStream
        .CompleteAndCopyToDelayed(new WritableStream(memoryStream));
    return memoryStream.ToArray();
  }

  private void AssertSequence_<TEnumerable>(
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

  private string ConvertSequenceToString_(IEnumerable enumerable) {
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