using System;
using System.Numerics;
using System.Runtime.CompilerServices;


namespace schema.binary.types.color;

internal static class ColorChannelHelper {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte Expand4To8(byte v) => (byte) ((v << 4) | v);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte Expand5To8(byte v) => (byte) ((v << 3) | (v >> 2));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte Expand6To8(byte v) => (byte) ((v << 2) | (v >> 4));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte FloatToByte(float v) {
    if (v <= 0f) {
      return 0;
    }
    if (v >= 1f) {
      return 255;
    }
    return (byte) Math.Round(v * 255f);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector4 ToVector4(byte r, byte g, byte b, byte a)
    => new(r / 255f, g / 255f, b / 255f, a / 255f);
}
