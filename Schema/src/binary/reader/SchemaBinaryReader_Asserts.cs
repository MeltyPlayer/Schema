using System;
using System.Runtime.CompilerServices;

namespace schema.binary;

public sealed partial class SchemaBinaryReader {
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