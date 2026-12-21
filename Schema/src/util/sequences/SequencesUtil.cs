using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
#if NET8_0_OR_GREATER
using System.Runtime.InteropServices;
#endif


namespace schema.util.sequences;

public static class SequencesUtil {
  private static void AssertLengthNonnegative_(int length) {
    if (length < 0) {
      throw new Exception("Expected length to be nonnegative!");
    }
  }

  public static T[] AllocateEmptyArray<T>(int length) {
    SequencesUtil.AssertLengthNonnegative_(length);
    return length == 0 ? Array.Empty<T>() : new T[length];
  }

  public static T[] AllocateOrReuseArray<T>(T[]? existing, int length) {
    SequencesUtil.AssertLengthNonnegative_(length);
    if (existing != null && existing.Length == length) {
      return existing;
    }

    return length == 0 ? Array.Empty<T>() : new T[length];
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static T[] AllocateUninitializedArray<T>(int length)
      where T : unmanaged {
    SequencesUtil.AssertLengthNonnegative_(length);
    if (length == 0) {
      return Array.Empty<T>();
    }

#if NET5_0_OR_GREATER
    return GC.AllocateUninitializedArray<T>(length);
#else
    return new T[length];
#endif
  }

  public static T[] AllocateOrReuseUnmanagedArray<T>(
      T[]? existing,
      int length) where T : unmanaged {
    SequencesUtil.AssertLengthNonnegative_(length);
    if (existing != null && existing.Length == length) {
      return existing;
    }

    return SequencesUtil.AllocateUninitializedArray<T>(length);
  }

  public static ImmutableArray<T> MoveToImmutableArray<T>(T[] array) {
#if NET8_0_OR_GREATER
    return ImmutableCollectionsMarshal.AsImmutableArray(array);
#else
    return ImmutableArray.Create(array);
#endif
  }

  public static void PrepareListForRead<T>(List<T> list, int length) {
    SequencesUtil.AssertLengthNonnegative_(length);
    list.Clear();
    if (list.Capacity < length) {
      list.Capacity = length;
    }
  }

  public static void PrepareClassListForSoaRead<T>(List<T> list, int length)
      where T : class, new() {
    SequencesUtil.AssertLengthNonnegative_(length);
    var count = list.Count;
    if (count > length) {
      list.RemoveRange(length, count - length);
      count = length;
    }

    if (list.Capacity < length) {
      list.Capacity = length;
    }

    for (var i = 0; i < count; ++i) {
      if (list[i] == null) {
        list[i] = new T();
      }
    }

    for (var i = count; i < length; ++i) {
      list.Add(new T());
    }
  }

  public static void EnsureClassElementsInitialized<T>(Span<T> span)
      where T : class, new() {
    for (var i = 0; i < span.Length; ++i) {
      span[i] ??= new T();
    }
  }

  public static void PrepareListForOverwrite<T>(List<T> list, int length) {
    SequencesUtil.AssertLengthNonnegative_(length);
    var count = list.Count;
    if (count > length) {
      list.RemoveRange(length, count - length);
      return;
    }

    if (count == length) {
      return;
    }

    if (list.Capacity < length) {
      list.Capacity = length;
    }

#if NET8_0_OR_GREATER
    CollectionsMarshal.SetCount(list, length);
    if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
      CollectionsMarshal.AsSpan(list).Slice(count).Clear();
    }
#else
    for (var i = count; i < length; ++i) {
      list.Add(default!);
    }
#endif
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ImmutableArray<T> DrainToImmutable<T>(
      ImmutableArray<T>.Builder builder) {
#if NET8_0_OR_GREATER
    return builder.DrainToImmutable();
#else
    return builder.Count == builder.Capacity
        ? builder.MoveToImmutable()
        : builder.ToImmutable();
#endif
  }

  public static int EstimateRemainingElementCount(
      schema.binary.IBinaryReader br,
      int elementSize)
    => TryGetRemainingElementCount(br, elementSize, out var count) ? count : 0;

  public static bool TryGetRemainingElementCount(
      schema.binary.IBinaryReader br,
      int elementSize,
      out int count) {
    if (elementSize <= 0 ||
        (br is schema.binary.SchemaBinaryReader sbr &&
         sbr.IsUnboundedNonSeekableScope_)) {
      count = 0;
      return false;
    }

    var rem = br.Length - br.Position;
    count = rem <= 0 ? 0 : (int) Math.Min(int.MaxValue, rem / elementSize);
    return true;
  }

  public static void SetListFromArray<T>(List<T> list, T[] src) {
    list.Clear();
    if (src.Length == 0) {
      return;
    }

#if NET8_0_OR_GREATER
    CollectionsMarshal.SetCount(list, src.Length);
    src.AsSpan().CopyTo(CollectionsMarshal.AsSpan(list));
#else
    if (list.Capacity < src.Length) {
      list.Capacity = src.Length;
    }
    list.AddRange(src);
#endif
  }

  public static T[] CloneAndResizeSequence<T>(T[]? list, int length)
      where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list != null && list.Length == length) {
      return list;
    }

    if (length == 0) {
      return Array.Empty<T>();
    }

    var result = new T[length];
    var copyCount = 0;
    if (list != null) {
      copyCount = Math.Min(list.Length, length);
      if (copyCount > 0) {
        Array.Copy(list, result, copyCount);
      }
    }

    if (!typeof(T).IsValueType) {
      for (var i = copyCount; i < length; ++i) {
        result[i] = new T();
      }
    }

    return result;
  }

  public static ImmutableArray<T> CloneAndResizeSequence<T>(
      ImmutableArray<T>? list,
      int length) where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list is { IsDefault: false } arr) {
      if (arr.Length == length) {
        return arr;
      }

      if (length == 0) {
        return ImmutableArray<T>.Empty;
      }

      var result = new T[length];
      var copyCount = Math.Min(arr.Length, length);
      if (copyCount > 0) {
        arr.CopyTo(0, result, 0, copyCount);
      }

      if (!typeof(T).IsValueType) {
        for (var i = copyCount; i < length; ++i) {
          result[i] = new T();
        }
      }

      return MoveToImmutableArray(result);
    }

    if (length == 0) {
      return ImmutableArray<T>.Empty;
    }

    var emptyResult = new T[length];
    if (!typeof(T).IsValueType) {
      for (var i = 0; i < length; ++i) {
        emptyResult[i] = new T();
      }
    }

    return MoveToImmutableArray(emptyResult);
  }

  public static void ResizeSequenceInPlace<T>(List<T> list, int length)
      where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    var count = list.Count;
    if (count > length) {
      list.RemoveRange(length, count - length);
      return;
    }

    if (count == length) {
      return;
    }

    if (list.Capacity < length) {
      list.Capacity = length;
    }

#if NET8_0_OR_GREATER
    if (typeof(T).IsValueType) {
      CollectionsMarshal.SetCount(list, length);
      var added = CollectionsMarshal.AsSpan(list).Slice(count);
      added.Clear();
      return;
    }
#endif

    for (var i = count; i < length; ++i) {
      list.Add(new T());
    }
  }

  public static void ResizeSequenceInPlace<T>(IList<T> list, int length)
      where T : new() {
    if (list is List<T> concreteList) {
      ResizeSequenceInPlace(concreteList, length);
      return;
    }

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

    if (length == 0) {
      return Array.Empty<string>();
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

    if (length == 0) {
      return ImmutableArray<string>.Empty;
    }

    var result = new string[length];
    var copyCount = hasArray ? Math.Min(existing.Length, length) : 0;
    if (copyCount > 0) {
      existing.CopyTo(0, result, 0, copyCount);
    }

    for (var i = copyCount; i < length; ++i) {
      result[i] = "";
    }

    return MoveToImmutableArray(result);
  }

  public static void ResizeSequenceInPlace(List<string> list, int length) {
    SequencesUtil.AssertLengthNonnegative_(length);

    var count = list.Count;
    if (count > length) {
      list.RemoveRange(length, count - length);
      return;
    }

    if (count == length) {
      return;
    }

    if (list.Capacity < length) {
      list.Capacity = length;
    }

    for (var i = count; i < length; ++i) {
      list.Add("");
    }
  }

  public static void ResizeSequenceInPlace(IList<string> list, int length) {
    if (list is List<string> concreteList) {
      ResizeSequenceInPlace(concreteList, length);
      return;
    }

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

    var result = new List<T>(length);
    var copyCount = 0;
    if (list != null) {
      copyCount = Math.Min(list.Count, length);
      for (var i = 0; i < copyCount; ++i) {
        result.Add(list[i]);
      }
    }

    if (typeof(T).IsValueType) {
#if NET8_0_OR_GREATER
      CollectionsMarshal.SetCount(result, length);
      CollectionsMarshal.AsSpan(result).Slice(copyCount).Clear();
#else
      for (var i = copyCount; i < length; ++i) {
        result.Add(default!);
      }
#endif
    } else {
      for (var i = copyCount; i < length; ++i) {
        result.Add(new T());
      }
    }

    return result;
  }

  public static IReadOnlyList<T> CloneAndResizeSequence<T>(
      IReadOnlyList<T>? list,
      int length) where T : new() {
    SequencesUtil.AssertLengthNonnegative_(length);

    if (list != null && list.Count == length) {
      return list;
    }

    if (length == 0) {
      return Array.Empty<T>();
    }

    var result = new T[length];
    var copyCount = 0;
    if (list != null) {
      copyCount = Math.Min(list.Count, length);
      for (var i = 0; i < copyCount; ++i) {
        result[i] = list[i];
      }
    }

    if (!typeof(T).IsValueType) {
      for (var i = copyCount; i < length; ++i) {
        result[i] = new T();
      }
    }

    return result;
  }


  public static void ResizeSequenceInPlace<TSequence, T>(
      ISchemaSequence<TSequence, T> list,
      int length) where TSequence : ISchemaSequence<TSequence, T> {
    SequencesUtil.AssertLengthNonnegative_(length);
    list.ResizeInPlace(length);
  }

  public static TSequence CloneAndResizeSequence<TSequence, T>(
      IConstLengthSchemaSequence<TSequence, T> list,
      int length) where TSequence : IConstLengthSchemaSequence<TSequence, T> {
    SequencesUtil.AssertLengthNonnegative_(length);
    return list.CloneWithNewLength(length);
  }

  public static TSequence CloneAndResizeSequence<TSequence, T>(
      IReadOnlySchemaSequence<TSequence, T> list,
      int length) where TSequence : IReadOnlySchemaSequence<TSequence, T> {
    SequencesUtil.AssertLengthNonnegative_(length);
    return list.CloneWithNewLength(length);
  }
}