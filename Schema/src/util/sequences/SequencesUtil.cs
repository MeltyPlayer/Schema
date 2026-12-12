using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using schema.util.enumerables;


namespace schema.util.sequences;

public static class SequencesUtil {
  private static void AssertLengthNonnegative_(int length) {
    if (length < 0) {
      throw new Exception("Expected length to be nonnegative!");
    }
  }

  public static T[] CloneAndResizeSequence<T>(T[]? list, int length)
      where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list != null && list.Length == length) {
      return list;
    }

    return list.Resized(length).ToArray();
  }

  public static ImmutableArray<T> CloneAndResizeSequence<T>(
      ImmutableArray<T>? list,
      int length) where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list is { IsDefault: false } arr) {
      if (arr.Length == length) {
        return arr;
      }

      return ((ImmutableArray<T>?) arr).Resized<T>(length).ToImmutableArray();
    }

    return ((ImmutableArray<T>?) null).Resized<T>(length).ToImmutableArray();
  }


  public static void ResizeSequenceInPlace<T>(IList<T> list, int length)
      where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);
    while (list.Count > length) {
      list.RemoveAt(list.Count - 1);
    }

    while (list.Count < length) {
      list.Add(new T());
    }
  }

  public static string[] CloneAndResizeSequence(string[]? list, int length) {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list != null && list.Length == length) {
      return list;
    }

    var result = new string[length];
    var copyCount = list != null ? Math.Min(list.Length, length) : 0;
    if (list != null && copyCount > 0) {
      Array.Copy(list, result, copyCount);
    }

    for (var i = copyCount; i < length; ++i) {
      result[i] = "";
    }

    return result;
  }

  public static ImmutableArray<string> CloneAndResizeSequence(
      ImmutableArray<string>? list,
      int length) {
    SequencesUtil.AssertLengthNonnegative_(length);

    var hasArray = list is { IsDefault: false };
    var existing = hasArray ? list!.Value : default;
    if (hasArray && existing.Length == length) {
      return existing;
    }

    var builder = ImmutableArray.CreateBuilder<string>(length);
    var copyCount = hasArray ? Math.Min(existing.Length, length) : 0;
    for (var i = 0; i < copyCount; ++i) {
      builder.Add(existing[i]);
    }

    for (var i = copyCount; i < length; ++i) {
      builder.Add("");
    }

    return builder.MoveToImmutable();
  }

  public static void ResizeSequenceInPlace(IList<string> list, int length) {
    SequencesUtil.AssertLengthNonnegative_(length);
    while (list.Count > length) {
      list.RemoveAt(list.Count - 1);
    }

    while (list.Count < length) {
      list.Add("");
    }
  }

  public static IList<T> CloneAndResizeSequence<T>(IList<T>? list, int length)
      where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list != null && list.Count == length) {
      return list;
    }

    return list.Resized(length).ToList();
  }

  public static IReadOnlyList<T> CloneAndResizeSequence<T>(
      IReadOnlyList<T>? list,
      int length) where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list != null && list.Count == length) {
      return list;
    }

    return list.Resized(length).ToList();
  }


  public static void ResizeSequenceInPlace<TSequence, T>(
      IElements<TSequence, T> list,
      int length) where TSequence : IElements<TSequence, T> {
    SequencesUtil.AssertLengthNonnegative_(length);
    list.ResizeInPlace(length);
  }

  public static TSequence CloneAndResizeSequence<TSequence, T>(
      IConstLengthElements<TSequence, T> list,
      int length) where TSequence : IConstLengthElements<TSequence, T> {
    SequencesUtil.AssertLengthNonnegative_(length);
    return list.CloneWithNewLength(length);
  }

  public static TSequence CloneAndResizeSequence<TSequence, T>(
      IReadOnlyElements<TSequence, T> list,
      int length) where TSequence : IReadOnlyElements<TSequence, T> {
    SequencesUtil.AssertLengthNonnegative_(length);
    return list.CloneWithNewLength(length);
  }
}