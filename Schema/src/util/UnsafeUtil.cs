#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;


namespace schema.util;

public static class UnsafeUtil {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Span<T> AsSpan<T>(ref T value)
    => MemoryMarshal.CreateSpan(ref value, 1);
}
#endif