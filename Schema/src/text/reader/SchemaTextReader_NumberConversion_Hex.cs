using System;
using System.Runtime.CompilerServices;

using schema.util.asserts;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  private readonly struct HexByteSpanParser : ISpanValueParser<byte> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte Parse(ReadOnlySpan<char> span) => ConvertHexByte_(span);
  }

  private readonly struct HexSByteSpanParser : ISpanValueParser<sbyte> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public sbyte Parse(ReadOnlySpan<char> span) => ConvertHexSByte_(span);
  }

  private readonly struct HexInt16SpanParser : ISpanValueParser<short> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short Parse(ReadOnlySpan<char> span) => ConvertHexInt16_(span);
  }

  private readonly struct HexUInt16SpanParser : ISpanValueParser<ushort> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ushort Parse(ReadOnlySpan<char> span) => ConvertHexUInt16_(span);
  }

  private readonly struct HexInt32SpanParser : ISpanValueParser<int> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Parse(ReadOnlySpan<char> span) => ConvertHexInt32_(span);
  }

  private readonly struct HexUInt32SpanParser : ISpanValueParser<uint> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint Parse(ReadOnlySpan<char> span) => ConvertHexUInt32_(span);
  }

  private readonly struct HexInt64SpanParser : ISpanValueParser<long> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long Parse(ReadOnlySpan<char> span) => ConvertHexInt64_(span);
  }

  private readonly struct HexUInt64SpanParser : ISpanValueParser<ulong> {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong Parse(ReadOnlySpan<char> span) => ConvertHexUInt64_(span);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static byte ConvertHexByte_(ReadOnlySpan<char> span)
    => (byte) ParseHexUlongLessThan_(span, byte.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static sbyte ConvertHexSByte_(ReadOnlySpan<char> span)
    => (sbyte) ParseHexLongWithinRange(span, sbyte.MinValue, sbyte.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static short ConvertHexInt16_(ReadOnlySpan<char> span)
    => (short) ParseHexLongWithinRange(span, short.MinValue, short.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static ushort ConvertHexUInt16_(ReadOnlySpan<char> span)
    => (ushort) ParseHexUlongLessThan_(span, ushort.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int ConvertHexInt32_(ReadOnlySpan<char> span)
    => (int) ParseHexLongWithinRange(span, int.MinValue, int.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint ConvertHexUInt32_(ReadOnlySpan<char> span)
    => (uint) ParseHexUlongLessThan_(span, uint.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static long ConvertHexInt64_(ReadOnlySpan<char> span)
    => ParseHexLongWithinRange(span, long.MinValue, long.MaxValue);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static ulong ConvertHexUInt64_(ReadOnlySpan<char> span) => ParseHexUlong_(span);

  public static long ParseHexLongWithinRange(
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

    if (span.Length - i >= 2 &&
        span[i] == '0' &&
        (span[i + 1] == 'x' || span[i + 1] == 'X')) {
      i += 2;
      if (span.Length == i) {
        Asserts.Fail("Span only contained hex prefix");
      }
    }

    long result;
    if (negative) {
      var maxNegMag = minValue < 0 ? unchecked((ulong) (-minValue)) : 0UL;
      var mag = ParseHexUlongLessThan_(span[i..], maxNegMag);
      result = unchecked(-(long) mag);
    } else {
      var maxPosMag = maxValue >= 0 ? (ulong) maxValue : 0UL;
      var mag = ParseHexUlongLessThan_(span[i..], maxPosMag);
      result = (long) mag;
    }

    if (result < minValue || result > maxValue) {
      Asserts.Fail($"Expected value in range [{minValue}, {maxValue}], got {result}");
    }

    return result;
  }

  public static ulong ParseHexUlongLessThan_(
      ReadOnlySpan<char> span,
      ulong maxValue) {
    var value = ParseHexUlong_(span);
    if (value > maxValue) {
      Asserts.Fail($"Expected to read value less than or equal to: {maxValue}");
    }

    return value;
  }

  public static ulong ParseHexUlong_(ReadOnlySpan<char> span) {
    Asserts.False(span.IsEmpty, "Span was empty");

    ulong accumulator = 0;
    for (var i = 0; i < span.Length; i++) {
      var c = span[i];
      uint digit = ParseHexDigit_(c);

      if (digit > 15) {
        Asserts.Fail($"Unexpected character in hex number: {c}");
      }

      // Check before shifting left by 4 bits (equivalent to * 16)
      if (accumulator > (ulong.MaxValue >> 4)) {
        Asserts.Fail("Overflow when parsing hex number");
      }

      accumulator = (accumulator << 4) | digit;
    }

    return accumulator;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint ParseHexDigit_(char c) {
    uint digit = (uint) (c - '0');
    if (digit <= 9) {
      return digit;
    }

    // Bitwise OR with 0x20 folds uppercase 'A'-'F' into lowercase 'a'-'f'
    uint letter = (uint) ((c | 0x20) - 'a');
    if (letter <= 5) {
      return letter + 10;
    }

    return uint.MaxValue; // Invalid character
  }
}