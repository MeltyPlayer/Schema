using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  private static readonly float[] UN8_LUT_ = CreateUn8Lut_();
  private static readonly float[] SN8_LUT_ = CreateSn8Lut_();

  private static float[] CreateUn8Lut_() {
    var lut = new float[256];
    for (var i = 0; i < 256; ++i) {
      lut[i] = i / 255f;
    }
    return lut;
  }

  private static float[] CreateSn8Lut_() {
    var lut = new float[256];
    for (var i = 0; i < 256; ++i) {
      lut[i] = Math.Max((sbyte) (byte) i / 127f, -1f);
    }
    return lut;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static byte ConvertByte_(ReadOnlySpan<byte> buffer, int i)
    => buffer[i];

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static sbyte ConvertSByte_(ReadOnlySpan<byte> buffer, int i)
    => (sbyte) buffer[i];

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int ConvertInt24_(ReadOnlySpan<byte> buffer, int i, bool isBigEndian) {
    var baseIdx = 3 * i;
    var raw = isBigEndian
        ? (buffer[baseIdx] << 16) |
          (buffer[baseIdx + 1] << 8) |
          buffer[baseIdx + 2]
        : (buffer[baseIdx + 2] << 16) |
          (buffer[baseIdx + 1] << 8) |
          buffer[baseIdx];
    return (raw << 8) >> 8;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint ConvertUInt24_(ReadOnlySpan<byte> buffer, int i, bool isBigEndian) {
    var baseIdx = 3 * i;
    return (uint) (isBigEndian
        ? (buffer[baseIdx] << 16) |
          (buffer[baseIdx + 1] << 8) |
          buffer[baseIdx + 2]
        : (buffer[baseIdx + 2] << 16) |
          (buffer[baseIdx + 1] << 8) |
          buffer[baseIdx]);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static float ConvertHalf_(ushort value)
#if NET6_0_OR_GREATER
    => (float) BitConverter.UInt16BitsToHalf(value);
#else
    => Half.ToHalf(value);
#endif

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static float ConvertSn8_(byte raw) => SN8_LUT_[raw];

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static float ConvertUn8_(byte raw) => UN8_LUT_[raw];

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static float ConvertSn16_(short value)
    => Math.Max(value / 32767f, -1f);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static float ConvertUn16_(ushort value) => value / 65535f;
}