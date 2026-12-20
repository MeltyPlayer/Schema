#if NET8_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace schema.binary;

public static class BinaryReaderStaticExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static T ReadNewStatic<T>(this IBinaryReader br)
      where T : IBinaryDeserializable<T>
    => T.ReadNew(br);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadNewsStatic<T>(this IBinaryReader br, Span<T> dst)
      where T : IBinaryDeserializable<T> {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = T.ReadNew(br);
    }
  }
}
#endif

