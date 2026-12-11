using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace schema.binary {
  public static class SpanExtensions {
#if !NET5_0_OR_GREATER
    private class ListDummy<T> {
      internal T[] Items = null!;
    }
#endif

    public static Span<T> AsSpan<T>(this List<T> list) where T : unmanaged
#if NET5_0_OR_GREATER
      => CollectionsMarshal.AsSpan(list);
#else
      => Unsafe.As<ListDummy<T>>(list).Items.AsSpan(0, list.Count);
#endif
  }
}