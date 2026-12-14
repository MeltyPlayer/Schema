using System.Runtime.CompilerServices;


namespace schema.binary.types.color;

internal static class ColorConversionHelper {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static float Clamp01(float value)
    => value <= 0f ? 0f : (value >= 1f ? 1f : value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte NormalizedToByte(float value)
    => (byte) (Clamp01(value) * 255f + 0.5f);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ushort NormalizedToUInt10(float value)
    => (ushort) (Clamp01(value) * 1023f + 0.5f);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte NormalizedToUInt2(float value)
    => (byte) (Clamp01(value) * 3f + 0.5f);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte Expand4To8(byte value) {
    var v = (byte) (value & 0x0F);
    return (byte) ((v << 4) | v);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte Expand5To8(byte value) {
    var v = (byte) (value & 0x1F);
    return (byte) ((v << 3) | (v >> 2));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte Expand6To8(byte value) {
    var v = (byte) (value & 0x3F);
    return (byte) ((v << 2) | (v >> 4));
  }
}

