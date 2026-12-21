using System;
#if NET8_0_OR_GREATER
using System.Buffers.Binary;
#endif
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;


namespace schema.binary;

public interface ISpanElementReverser {
  void Reverse(Span<byte> span);
  void ReverseElements(Span<byte> span, int stride);
}

public class SpanElementReverser : ISpanElementReverser {
  public void Reverse(Span<byte> span) => span.Reverse();

  public void ReverseElements(Span<byte> bytes, int stride)
    => ReverseElementsStatic(bytes, stride);

  internal static void ReverseElementsStatic(Span<byte> bytes, int stride) {
    if (stride <= 0 || (bytes.Length % stride) != 0) {
      throw new ArgumentOutOfRangeException(nameof(stride));
    }
    if (stride == 1) {
      return;
    }
#if NET8_0_OR_GREATER
    if (stride == 2) {
      var shorts = bytes.Cast<byte, short>();
      BinaryPrimitives.ReverseEndianness(shorts, shorts);
      return;
    }

    if (stride == 4) {
      var ints = bytes.Cast<byte, int>();
      BinaryPrimitives.ReverseEndianness(ints, ints);
      return;
    }

    if (stride == 8) {
      var longs = bytes.Cast<byte, long>();
      BinaryPrimitives.ReverseEndianness(longs, longs);
      return;
    }
#else
    if (stride == 2) {
      var shorts = bytes.Cast<byte, ushort>();
      for (var i = 0; i < shorts.Length; ++i) {
        var v = shorts[i];
        shorts[i] = (ushort) ((v >> 8) | (v << 8));
      }

      return;
    }

    if (stride == 4) {
      var ints = bytes.Cast<byte, uint>();
      for (var i = 0; i < ints.Length; ++i) {
        ints[i] = ReverseUInt32_(ints[i]);
      }

      return;
    }

    if (stride == 8) {
      var longs = bytes.Cast<byte, ulong>();
      for (var i = 0; i < longs.Length; ++i) {
        var v = longs[i];
        longs[i] = ((ulong) ReverseUInt32_((uint) v) << 32) |
                   ReverseUInt32_((uint) (v >> 32));
      }

      return;
    }
#endif

    for (var i = 0; i < bytes.Length; i += stride) {
      bytes.Slice(i, stride).Reverse();
    }
  }

#if !NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint ReverseUInt32_(uint v)
    => ((v & 0x000000FFu) << 24) |
       ((v & 0x0000FF00u) << 8) |
       ((v & 0x00FF0000u) >> 8) |
       ((v & 0xFF000000u) >> 24);
#endif
}

public class NoopSpanElementReverser : ISpanElementReverser {
  public void Reverse(Span<byte> span) { }
  public void ReverseElements(Span<byte> span, int stride) { }
}

