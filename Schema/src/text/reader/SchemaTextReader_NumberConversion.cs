using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using csFastFloat;

using schema.util.asserts;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  private delegate T ConvertSpanToValue<T>(ReadOnlySpan<char> text);

  private byte ConvertByte_(ReadOnlySpan<char> span)
    => (byte) ParseUlongLessThan_(span, byte.MaxValue);

  private sbyte ConvertSByte_(ReadOnlySpan<char> span)
    => (sbyte) ParseLongWithinRange(span, sbyte.MinValue, sbyte.MaxValue);

  private short ConvertInt16_(ReadOnlySpan<char> span)
    => (short) ParseLongWithinRange(span, short.MinValue, short.MaxValue);

  private ushort ConvertUInt16_(ReadOnlySpan<char> span)
    => (ushort) ParseUlongLessThan_(span, ushort.MaxValue);

  private int ConvertInt32_(ReadOnlySpan<char> span)
    => (int) ParseLongWithinRange(span, int.MinValue, int.MaxValue);

  private uint ConvertUInt32_(ReadOnlySpan<char> span)
    => (uint) ParseUlongLessThan_(span, uint.MaxValue);

  private long ConvertInt64_(ReadOnlySpan<char> span)
    => ParseLongWithinRange(span, long.MinValue, long.MaxValue);

  private ulong ConvertUInt64_(ReadOnlySpan<char> span) => ParseUlong_(span);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private float ConvertSingle_(ReadOnlySpan<char> span)
    => FastFloatParser.ParseFloat(span);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private double ConvertDouble_(ReadOnlySpan<char> span)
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

  private static ReadOnlySpan<char> TrimNumberToken_(
      string token,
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
        start + 1 < end &&
        token[start + 1] is 'x' or 'X') {
      start += 2;
    }

    return token.AsSpan(start, end - start);
  }

  private static T[] ConvertSplitValues_<T>(
      IEnumerable<string> tokens,
      ConvertSpanToValue<T> converter,
      bool isHex = false) {
    var result = new List<T>();
    foreach (var token in tokens) {
      var trimmed = TrimNumberToken_(token, isHex);
      if (!trimmed.IsEmpty) {
        result.Add(converter(trimmed));
      }
    }

    return result.ToArray();
  }

  private static T?[] ConvertSplitValuesIncludingEmpty_<T>(
      IEnumerable<string> tokens,
      ConvertSpanToValue<T> converter,
      bool isHex = false) where T : struct {
    var result = new List<T?>();
    foreach (var token in tokens) {
      var trimmed = TrimNumberToken_(token, isHex);
      result.Add(trimmed.IsEmpty ? null : converter(trimmed));
    }

    return result.ToArray();
  }
}