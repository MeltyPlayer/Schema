using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;


namespace schema.util;

public static class UnsafeUtil {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Span<T> AsSpan<T>(ref T value)
#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
    => MemoryMarshal.CreateSpan(ref value, 1);
#else
    => UnsafeAsSpanFallback_(ref value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static unsafe Span<T> UnsafeAsSpanFallback_<T>(ref T value)
    => new(Unsafe.AsPointer(ref value), 1);
#endif
}