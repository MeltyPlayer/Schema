using System;
using System.Buffers;
using System.Runtime.CompilerServices;

namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertBytes(ReadOnlySpan<byte> expectedBytes) {
    if (expectedBytes.IsEmpty) {
      return;
    }

    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= expectedBytes.Length) {
      var actual = new ReadOnlySpan<byte>(
          this.windowArray_,
          pos,
          expectedBytes.Length);
      this.windowPos_ = pos + expectedBytes.Length;
      if (!actual.SequenceEqual(expectedBytes)) {
        ThrowExpectedBytesFailed_(expectedBytes, actual);
      }
      return;
    }

    this.AssertBytesSlow_(expectedBytes);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void AssertBytesSlow_(ReadOnlySpan<byte> expectedBytes) {
    byte[]? rented = null;
    Span<byte> buf = expectedBytes.Length <= 256
        ? stackalloc byte[expectedBytes.Length]
        : (rented = ArrayPool<byte>.Shared.Rent(expectedBytes.Length))
          .AsSpan(0, expectedBytes.Length);
    try {
      this.ReadBytesSlow_(buf);
      if (!((ReadOnlySpan<byte>) buf).SequenceEqual(expectedBytes)) {
        ThrowExpectedBytesFailed_(expectedBytes, buf);
      }
    } finally {
      if (rented != null) {
        ArrayPool<byte>.Shared.Return(rented);
      }
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowExpectedBytesFailed_(
      ReadOnlySpan<byte> expectedBytes,
      ReadOnlySpan<byte> actualBytes)
    => throw new SchemaAssertionException(
        $"Expected bytes {FormatBytesHex_(actualBytes)} to be {FormatBytesHex_(expectedBytes)}");

  private static string FormatBytesHex_(ReadOnlySpan<byte> bytes) {
    var limit = Math.Min(bytes.Length, 16);
    var parts = new string[limit];
    for (var i = 0; i < limit; ++i) {
      parts[i] = $"0x{bytes[i]:X2}";
    }
    var joined = string.Join(", ", parts);
    return bytes.Length > limit ? $"[{joined}, ...]" : $"[{joined}]";
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void AssertStrings_(ReadOnlySpan<char> expectedValue,
                                     ReadOnlySpan<char> actualValue) {
    if (!expectedValue.SequenceEqual(actualValue)) {
      throw new SchemaAssertionException(
          $"Expected {actualValue.ToString()} to be {expectedValue.ToString()}");
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static void Assert_<T>(T expectedValue, T actualValue) {
    if (!expectedValue.Equals(actualValue)) {
      throw new SchemaAssertionException(
          $"Expected {actualValue} to be {expectedValue}");
    }
  }

  internal static void ThrowAssertionFailed(string message)
    => throw new SchemaAssertionException(message);

  internal static void AssertAlmost_(double expectedValue,
                                     double actualValue,
                                     double delta = .01) {
    if (expectedValue == actualValue ||
        (double.IsNaN(expectedValue) && double.IsNaN(actualValue))) {
      return;
    }

    if (!(Math.Abs(expectedValue - actualValue) <= delta)) {
      throw new SchemaAssertionException(
          $"Expected {actualValue} to be {expectedValue}");
    }
  }

  private class SchemaAssertionException : Exception {
    public SchemaAssertionException(string message) : base(message) { }

    public SchemaAssertionException(string message, Exception innerException)
        : base(message, innerException) { }
  }
}