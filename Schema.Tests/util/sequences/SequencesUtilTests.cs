using System;
using System.Collections.Generic;
using System.Collections.Immutable;

using NUnit.Framework;


namespace schema.util.sequences;

public class SequencesUtilTests {
  [Test]
  public void TestNegativeLengthThrows() {
    const int badLength = -1;
    Assert.That(() => SequencesUtil.CloneAndResizeSequence((int[]?) null, badLength), Throws.Exception);
    Assert.That(() => SequencesUtil.CloneAndResizeSequence((ImmutableArray<int>?) null, badLength), Throws.Exception);
    Assert.That(() => SequencesUtil.CloneAndResizeSequence((IList<int>?) null, badLength), Throws.Exception);
    Assert.That(() => SequencesUtil.CloneAndResizeSequence((IReadOnlyList<int>?) null, badLength), Throws.Exception);
    Assert.That(() => SequencesUtil.ResizeSequenceInPlace(new List<int> { 0, 0, 0 }, badLength), Throws.Exception);
  }

  [Test]
  public void TestResizeOriginallyNull() {
    int[] expected = [0, 0, 0];
    CollectionAssert.AreEqual(expected, SequencesUtil.CloneAndResizeSequence((int[]?) null, 3));
    CollectionAssert.AreEqual(expected, SequencesUtil.CloneAndResizeSequence((ImmutableArray<int>?) null, 3));
    CollectionAssert.AreEqual(expected, SequencesUtil.CloneAndResizeSequence((IList<int>?) null, 3));
    CollectionAssert.AreEqual(expected, SequencesUtil.CloneAndResizeSequence((IReadOnlyList<int>?) null, 3));
  }

  [Test]
  [TestCase(4, new[] { 1, 2, 3, 0 }, false)]
  [TestCase(2, new[] { 1, 2 }, false)]
  [TestCase(3, new[] { 1, 2, 3 }, true)]
  public void TestCloneAndResizeAcrossSequenceTypes(
      int targetLength,
      int[] expected,
      bool expectSameInstance) {
    var array = new[] { 1, 2, 3 };
    var resizedArray = SequencesUtil.CloneAndResizeSequence(array, targetLength);
    CollectionAssert.AreEqual(expected, resizedArray);
    if (expectSameInstance) {
      Assert.AreSame(array, resizedArray);
    }

    var immutable = (ImmutableArray<int>?) new[] { 1, 2, 3 }.ToImmutableArray();
    CollectionAssert.AreEqual(expected, SequencesUtil.CloneAndResizeSequence(immutable, targetLength));

    var list = new List<int> { 1, 2, 3 };
    var resizedList = SequencesUtil.CloneAndResizeSequence((IList<int>) list, targetLength);
    var resizedRoList = SequencesUtil.CloneAndResizeSequence((IReadOnlyList<int>) list, targetLength);
    CollectionAssert.AreEqual(expected, resizedList);
    CollectionAssert.AreEqual(expected, resizedRoList);
    if (expectSameInstance) {
      Assert.AreSame(list, resizedList);
      Assert.AreSame(list, resizedRoList);
    } else {
      Assert.AreNotSame(list, resizedList);
      Assert.AreNotSame(list, resizedRoList);
    }

    var inPlaceList = new List<int> { 1, 2, 3 };
    SequencesUtil.ResizeSequenceInPlace(inPlaceList, targetLength);
    CollectionAssert.AreEqual(expected, inPlaceList);
  }

  [Test]
  public void TestDefaultImmutableArrayHandledSafely() {
    ImmutableArray<int>? defaultNullable = default(ImmutableArray<int>);
    CollectionAssert.AreEqual(new[] { 0, 0 }, SequencesUtil.CloneAndResizeSequence(defaultNullable, 2));

    ImmutableArray<string>? defaultStrings = default(ImmutableArray<string>);
    CollectionAssert.AreEqual(new[] { "", "" }, SequencesUtil.CloneAndResizeSequence(defaultStrings, 2));
  }

  [Test]
  public void TestAllocateAndPrepareSequenceHelpers() {
    var empty = SequencesUtil.AllocateEmptyArray<int>(0);
    Assert.AreEqual(0, empty.Length);

    Assert.That(SequencesUtil.AllocateUninitializedArray<int>(0),
                Is.SameAs(Array.Empty<int>()));
    Assert.AreEqual(4, SequencesUtil.AllocateUninitializedArray<int>(4).Length);
    Assert.Throws<Exception>(
        () => SequencesUtil.AllocateUninitializedArray<int>(-1));

    var reused = new[] { 10, 20 };
    Assert.That(SequencesUtil.AllocateOrReuseArray(reused, 2), Is.SameAs(reused));

    var unmanaged = SequencesUtil.AllocateOrReuseUnmanagedArray<int>(null, 4);
    Assert.AreEqual(4, unmanaged.Length);

    var imm = SequencesUtil.MoveToImmutableArray([1, 2, 3]);
    CollectionAssert.AreEqual(new[] { 1, 2, 3 }, imm);

    var list = new List<string> { "a", "b", "c" };
    SequencesUtil.PrepareListForRead(list, 5);
    Assert.AreEqual(0, list.Count);
    Assert.That(list.Capacity, Is.GreaterThanOrEqualTo(5));

    SequencesUtil.ResizeSequenceInPlace(list, 2);
    CollectionAssert.AreEqual(new[] { "", "" }, list);
  }
}
