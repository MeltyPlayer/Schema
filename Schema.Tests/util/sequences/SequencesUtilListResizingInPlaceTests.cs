using System;
using System.Collections.Generic;

using NUnit.Framework;


namespace schema.util.sequences;

public class SequencesUtilListResizingInPlaceTests {
  [Test]
  public void TestResizeListNegativeThrowsError() {
    Assert.That(
        () => SequencesUtil.ResizeSequenceInPlace(
            new List<int> { 0, 0, 0 },
            -1),
        Throws.Exception);
  }

  [Test]
  public void TestResizeListGrowing() {
    var inputList = new List<int> { 1, 2, 3 };
    SequencesUtil.ResizeSequenceInPlace(inputList, 4);
    CollectionAssert.AreEqual(new List<int> { 1, 2, 3, 0 }, inputList);
  }

  [Test]
  public void TestResizeListShrinking() {
    var inputList = new List<int> { 1, 2, 3 };
    SequencesUtil.ResizeSequenceInPlace(inputList, 2);
    CollectionAssert.AreEqual(new List<int> { 1, 2 }, inputList);
  }

  [Test]
  public void TestResizingListLengthIsSame() {
    var inputList = new List<int> { 1, 2, 3 };
    SequencesUtil.ResizeSequenceInPlace(inputList, 3);
    CollectionAssert.AreEqual(new List<int> { 1, 2, 3 }, inputList);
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