using System;
using System.Buffers;
using System.Runtime.CompilerServices;

using csFastFloat;

using schema.util.asserts;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  private interface ISpanValueParser<out T> {
    T Parse(ReadOnlySpan<char> text);
  }

  private readonly struct ByteSpanParser : ISpanValueParser<byte> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Parse(ReadOnlySpan<char> span) => ConvertByte_(span);
  }

  private readonly struct SByteSpanParser : ISpanValueParser<sbyte> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public sbyte Parse(ReadOnlySpan<char> span) => ConvertSByte_(span);
  }

  private readonly struct Int16SpanParser : ISpanValueParser<short> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short Parse(ReadOnlySpan<char> span) => ConvertInt16_(span);
  }

  private readonly struct UInt16SpanParser : ISpanValueParser<ushort> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ushort Parse(ReadOnlySpan<char> span) => ConvertUInt16_(span);
  }

  private readonly struct Int32SpanParser : ISpanValueParser<int> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Parse(ReadOnlySpan<char> span) => ConvertInt32_(span);
  }

  private readonly struct UInt32SpanParser : ISpanValueParser<uint> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint Parse(ReadOnlySpan<char> span) => ConvertUInt32_(span);
  }

  private readonly struct Int64SpanParser : ISpanValueParser<long> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long Parse(ReadOnlySpan<char> span) => ConvertInt64_(span);
  }

  private readonly struct UInt64SpanParser : ISpanValueParser<ulong> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong Parse(ReadOnlySpan<char> span) => ConvertUInt64_(span);
  }

  private readonly struct SingleSpanParser : ISpanValueParser<float> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Parse(ReadOnlySpan<char> span) => ConvertSingle_(span);
  }

  private readonly struct DoubleSpanParser : ISpanValueParser<double> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double Parse(ReadOnlySpan<char> span) => ConvertDouble_(span);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static byte ConvertByte_(ReadOnlySpan<char> span)
    => (byte) ParseUlongLessThan_(span, byte.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static sbyte ConvertSByte_(ReadOnlySpan<char> span)
    => (sbyte) ParseLongWithinRange(span, sbyte.MinValue, sbyte.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static short ConvertInt16_(ReadOnlySpan<char> span)
    => (short) ParseLongWithinRange(span, short.MinValue, short.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static ushort ConvertUInt16_(ReadOnlySpan<char> span)
    => (ushort) ParseUlongLessThan_(span, ushort.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int ConvertInt32_(ReadOnlySpan<char> span)
    => (int) ParseLongWithinRange(span, int.MinValue, int.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint ConvertUInt32_(ReadOnlySpan<char> span)
    => (uint) ParseUlongLessThan_(span, uint.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static long ConvertInt64_(ReadOnlySpan<char> span)
    => ParseLongWithinRange(span, long.MinValue, long.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static ulong ConvertUInt64_(ReadOnlySpan<char> span) => ParseUlong_(span);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static float ConvertSingle_(ReadOnlySpan<char> span)
    => FastFloatParser.ParseFloat(span);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static double ConvertDouble_(ReadOnlySpan<char> span)
    => FastDoubleParser.ParseDouble(span);

  public static long ParseLongWithinRange(
      ReadOnlySpan<char> span,
      long minValue,
      long maxValue) {
    Asserts.False(span.IsEmpty, "Span was empty");

    int i = 0;
    bool negative = false;
    if (span[0] == '-') {
      negative = true;
      i = 1;

      if (span.Length == 1) {
        Asserts.Fail("Span was only '-'");
      }
    } else if (span[0] == '+') {
      i = 1;
      if (span.Length == 1) {
        Asserts.Fail("Span was only '+'");
      }
    }

    long result;
    if (negative) {
      var maxNegMag = minValue < 0 ? unchecked((ulong) (-minValue)) : 0UL;
      var mag = ParseUlongLessThan_(span[i..], maxNegMag);
      result = unchecked(-(long) mag);
    } else {
      var maxPosMag = maxValue >= 0 ? (ulong) maxValue : 0UL;
      var mag = ParseUlongLessThan_(span[i..], maxPosMag);
      result = (long) mag;
    }

    if (result < minValue || result > maxValue) {
      Asserts.Fail($"Expected value in range [{minValue}, {maxValue}], got {result}");
    }

    return result;
  }

  public static ulong ParseUlongLessThan_(
      ReadOnlySpan<char> span,
      ulong maxValue) {
    var value = ParseUlong_(span);
    if (value > maxValue) {
      Asserts.Fail($"Expected to read value less than: {maxValue}");
    }

    return value;
  }

  public static ulong ParseUlong_(ReadOnlySpan<char> span) {
    Asserts.False(span.IsEmpty, "Span was empty");

    ulong accumulator = 0;
    for (var i = 0; i < span.Length; i++) {
      var c = span[i];

      uint digit = (uint) (span[i] - '0');
      if (digit > 9) {
        Asserts.Fail($"Unexpected character in number: {c}");
      }

      if (accumulator > (ulong.MaxValue - digit) / 10) {
        Asserts.Fail("Overflow when parsing number");
      }

      accumulator = accumulator * 10 + digit;
    }

    return accumulator;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static ReadOnlySpan<char> TrimNumberToken_(
      ReadOnlySpan<char> token,
      bool isHex = false) {
    var start = 0;
    while (start < token.Length &&
           token[start] is '\t' or ' ' or '\r' or '\n') {
      start++;
    }

    var end = token.Length;
    while (end > start && token[end - 1] is '\t' or ' ' or '\r' or '\n') {
      end--;
    }

    if (end - start == 0) {
      return ReadOnlySpan<char>.Empty;
    }

    if (isHex &&
        token[start] == '0' &&
        start + 2 < end &&
        token[start + 1] is 'x' or 'X') {
      start += 2;
    }

    return token.Slice(start, end - start);
  }

  private static void AppendSplitValue_<T, TParser>(
      ref T[]? buffer,
      ref int count,
      ReadOnlySpan<char> token,
      bool isHex) where TParser : struct, ISpanValueParser<T> {
    var trimmed = TrimNumberToken_(token, isHex);
    if (trimmed.IsEmpty) {
      return;
    }

    EnsureArrayPoolCapacity_(ref buffer, count);
    buffer![count++] = default(TParser).Parse(trimmed);
  }

  private static void AppendSplitValueIncludingEmpty_<T, TParser>(
      ref T?[]? buffer,
      ref int count,
      ReadOnlySpan<char> token,
      bool isHex)
      where T : struct
      where TParser : struct, ISpanValueParser<T> {
    var trimmed = TrimNumberToken_(token, isHex);
    EnsureArrayPoolCapacity_(ref buffer, count);
    buffer![count++] = trimmed.IsEmpty ? null : default(TParser).Parse(trimmed);
  }

  private static void EnsureArrayPoolCapacity_<T>(ref T[]? buffer, int count) {
    if (buffer == null) {
      buffer = ArrayPool<T>.Shared.Rent(32);
      return;
    }

    if (count >= buffer.Length) {
      var next = ArrayPool<T>.Shared.Rent(buffer.Length * 2);
      buffer.AsSpan(0, count).CopyTo(next);
      ArrayPool<T>.Shared.Return(buffer);
      buffer = next;
    }
  }

  private static T[] FinalizePooledArray_<T>(T[]? buffer, int count) {
    if (buffer == null || count == 0) {
      return Array.Empty<T>();
    }

    var result = new T[count];
    buffer.AsSpan(0, count).CopyTo(result);
    return result;
  }

  private static T[] ParseSplitSpanByChar_<T, TParser>(
      ReadOnlySpan<char> section,
      char separator,
      bool isHex) where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T>();
    }

    T[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = section.Slice(start).IndexOf(separator);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        if (!slice.IsEmpty) {
          AppendSplitValue_<T, TParser>(ref buffer, ref count, slice, isHex);
        }

        if (rel < 0) {
          break;
        }
        start += rel + 1;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T>.Shared.Return(buffer);
      }
    }
  }

  private static T?[] ParseSplitSpanByCharIncludingEmpty_<T, TParser>(
      ReadOnlySpan<char> section,
      char separator,
      bool isHex)
      where T : struct
      where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T?>();
    }

    T?[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = section.Slice(start).IndexOf(separator);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        AppendSplitValueIncludingEmpty_<T, TParser>(ref buffer, ref count, slice, isHex);
        if (rel < 0) {
          break;
        }
        start += rel + 1;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T?>.Shared.Return(buffer);
      }
    }
  }

  private static T[] ParseSplitSpanByChars_<T, TParser>(
      ReadOnlySpan<char> section,
      ReadOnlySpan<char> separators,
      bool isHex) where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T>();
    }

    T[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = separators.IsEmpty ? -1 : section.Slice(start).IndexOfAny(separators);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        if (!slice.IsEmpty) {
          AppendSplitValue_<T, TParser>(ref buffer, ref count, slice, isHex);
        }

        if (rel < 0) {
          break;
        }
        start += rel + 1;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T>.Shared.Return(buffer);
      }
    }
  }

  private static T?[] ParseSplitSpanByCharsIncludingEmpty_<T, TParser>(
      ReadOnlySpan<char> section,
      ReadOnlySpan<char> separators,
      bool isHex)
      where T : struct
      where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T?>();
    }

    T?[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = separators.IsEmpty ? -1 : section.Slice(start).IndexOfAny(separators);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        AppendSplitValueIncludingEmpty_<T, TParser>(ref buffer, ref count, slice, isHex);
        if (rel < 0) {
          break;
        }
        start += rel + 1;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T?>.Shared.Return(buffer);
      }
    }
  }

  private static T[] ParseSplitSpanByString_<T, TParser>(
      ReadOnlySpan<char> section,
      string separator,
      bool isHex) where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T>();
    }

    if (separator.Length == 0) {
      var single = TrimNumberToken_(section, isHex);
      return single.IsEmpty ? Array.Empty<T>() : [default(TParser).Parse(single)];
    }

    if (separator.Length == 1) {
      return ParseSplitSpanByChar_<T, TParser>(section, separator[0], isHex);
    }

    T[]? buffer = null;
    var count = 0;
    var sepSpan = separator.AsSpan();
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = section.Slice(start).IndexOf(sepSpan, StringComparison.Ordinal);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        if (!slice.IsEmpty) {
          AppendSplitValue_<T, TParser>(ref buffer, ref count, slice, isHex);
        }

        if (rel < 0) {
          break;
        }
        start += rel + sepSpan.Length;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T>.Shared.Return(buffer);
      }
    }
  }

  private static T?[] ParseSplitSpanByStringIncludingEmpty_<T, TParser>(
      ReadOnlySpan<char> section,
      string separator,
      bool isHex)
      where T : struct
      where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T?>();
    }

    if (separator.Length == 0) {
      var single = TrimNumberToken_(section, isHex);
      return [single.IsEmpty ? null : default(TParser).Parse(single)];
    }

    if (separator.Length == 1) {
      return ParseSplitSpanByCharIncludingEmpty_<T, TParser>(
          section,
          separator[0],
          isHex);
    }

    T?[]? buffer = null;
    var count = 0;
    var sepSpan = separator.AsSpan();
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = section.Slice(start).IndexOf(sepSpan, StringComparison.Ordinal);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        AppendSplitValueIncludingEmpty_<T, TParser>(ref buffer, ref count, slice, isHex);
        if (rel < 0) {
          break;
        }
        start += rel + sepSpan.Length;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T?>.Shared.Return(buffer);
      }
    }
  }

  private static T[] ParseSplitSpanByStrings_<T, TParser>(
      ReadOnlySpan<char> section,
      ReadOnlySpan<string> separators,
      bool isHex) where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T>();
    }

    T[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      for (var i = 0; i < section.Length; ++i) {
        var longestMatch = 0;
        var tail = section.Slice(i);
        for (var s = 0; s < separators.Length; ++s) {
          var sep = separators[s];
          if (sep.Length > longestMatch &&
              sep.Length <= tail.Length &&
              tail.Slice(0, sep.Length).SequenceEqual(sep.AsSpan())) {
            longestMatch = sep.Length;
          }
        }

        if (longestMatch > 0) {
          var slice = section.Slice(start, i - start);
          if (!slice.IsEmpty) {
            AppendSplitValue_<T, TParser>(ref buffer, ref count, slice, isHex);
          }

          i += longestMatch - 1;
          start = i + 1;
        }
      }

      var lastSlice = section.Slice(start);
      if (!lastSlice.IsEmpty) {
        AppendSplitValue_<T, TParser>(ref buffer, ref count, lastSlice, isHex);
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T>.Shared.Return(buffer);
      }
    }
  }

  private static T?[] ParseSplitSpanByStringsIncludingEmpty_<T, TParser>(
      ReadOnlySpan<char> section,
      ReadOnlySpan<string> separators,
      bool isHex)
      where T : struct
      where TParser : struct, ISpanValueParser<T> {
    if (section.IsEmpty) {
      return Array.Empty<T?>();
    }

    T?[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      for (var i = 0; i < section.Length; ++i) {
        var longestMatch = 0;
        var tail = section.Slice(i);
        for (var s = 0; s < separators.Length; ++s) {
          var sep = separators[s];
          if (sep.Length > longestMatch &&
              sep.Length <= tail.Length &&
              tail.Slice(0, sep.Length).SequenceEqual(sep.AsSpan())) {
            longestMatch = sep.Length;
          }
        }

        if (longestMatch > 0) {
          var slice = section.Slice(start, i - start);
          AppendSplitValueIncludingEmpty_<T, TParser>(ref buffer, ref count, slice, isHex);
          i += longestMatch - 1;
          start = i + 1;
        }
      }

      AppendSplitValueIncludingEmpty_<T, TParser>(
          ref buffer,
          ref count,
          section.Slice(start),
          isHex);
      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<T?>.Shared.Return(buffer);
      }
    }
  }
}