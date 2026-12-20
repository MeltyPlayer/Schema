using System;
using System.Runtime.CompilerServices;

namespace schema.util {
  public static class BitLogic {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double GetNegPow2_(byte exponent) {
      var bits = (long) (1023 - exponent) << 52;
      return Unsafe.As<long, double>(ref bits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double GetPosPow2_(byte exponent) {
      var bits = (long) (1023 + exponent) << 52;
      return Unsafe.As<long, double>(ref bits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint BytesNeededToContainBits(uint bits) {
      var floorBytes = bits >> 3;
      return (bits - (floorBytes << 3)) == 0 ? floorBytes : floorBytes + 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint CreateMask(int bits)
      => bits <= 0 ? 0u : bits >= 32 ? uint.MaxValue : (1u << bits) - 1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ConvertFixedPointToSingle(uint x,
                                                  byte signBits,
                                                  byte integerBits,
                                                  byte fractionBits) {
      float floatValue;
      if (signBits == 0) {
        floatValue = x;
      } else {
        var signMask = 1u << (integerBits + fractionBits);
        if ((x & signMask) != 0) {
          floatValue = unchecked((int) (x | ~(signMask - 1)));
        } else {
          floatValue = x;
        }
      }

      return floatValue * (float) GetNegPow2_(fractionBits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertFixedPointToDouble(uint x,
                                                   byte signBits,
                                                   byte integerBits,
                                                   byte fractionBits) {
      double doubleValue;
      if (signBits == 0) {
        doubleValue = x;
      } else {
        var signMask = 1u << (integerBits + fractionBits);
        if ((x & signMask) != 0) {
          doubleValue = unchecked((int) (x | ~(signMask - 1)));
        } else {
          doubleValue = x;
        }
      }

      return doubleValue * GetNegPow2_(fractionBits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint ConvertSingleToFixedPoint(float x,
                                                 byte signBits,
                                                 byte integerBits,
                                                 byte fractionBits)
      => (uint) ConvertDoubleToFixedPoint64(
             x,
             signBits,
             integerBits,
             fractionBits) &
         BitLogic.CreateMask(signBits + integerBits + fractionBits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint ConvertDoubleToFixedPoint(double x,
                                                 byte signBits,
                                                 byte integerBits,
                                                 byte fractionBits)
      => (uint) ConvertDoubleToFixedPoint64(
             x,
             signBits,
             integerBits,
             fractionBits) &
         BitLogic.CreateMask(signBits + integerBits + fractionBits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong ConvertDoubleToFixedPoint64(double x,
                                                    byte signBits,
                                                    byte integerBits,
                                                    byte fractionBits) {
      if (double.IsNaN(x)) {
        return 0UL;
      }
      var scaled = x * GetPosPow2_(fractionBits);
      ulong raw;
      if (signBits == 0) {
        if (scaled <= 0.0) {
          raw = 0UL;
        } else if (scaled >= 18446744073709551616.0) {
          raw = ulong.MaxValue;
        } else {
          raw = (ulong) scaled;
        }
      } else {
        if (scaled >= 9223372036854775808.0) {
          raw = unchecked((ulong) long.MaxValue);
        } else if (scaled <= -9223372036854775808.0) {
          raw = unchecked((ulong) long.MinValue);
        } else {
          raw = unchecked((ulong) (long) scaled);
        }
      }
      return raw & BitLogic.CreateMask64(signBits + integerBits + fractionBits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong CreateMask64(int bits)
      => bits <= 0 ? 0UL : bits >= 64 ? ulong.MaxValue : (1UL << bits) - 1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ConvertFixedPointToSingle(ulong x,
                                                  byte signBits,
                                                  byte integerBits,
                                                  byte fractionBits) {
      double floatValue;
      if (signBits == 0) {
        floatValue = x;
      } else {
        var totalValBits = integerBits + fractionBits;
        var signMask = 1UL << totalValBits;
        if ((x & signMask) != 0) {
          floatValue = unchecked((long) (x | ~(signMask - 1)));
        } else {
          floatValue = x;
        }
      }

      return (float) (floatValue * GetNegPow2_(fractionBits));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertFixedPointToDouble(ulong x,
                                                   byte signBits,
                                                   byte integerBits,
                                                   byte fractionBits) {
      double doubleValue;
      if (signBits == 0) {
        doubleValue = x;
      } else {
        var totalValBits = integerBits + fractionBits;
        var signMask = 1UL << totalValBits;
        if ((x & signMask) != 0) {
          doubleValue = unchecked((long) (x | ~(signMask - 1)));
        } else {
          doubleValue = x;
        }
      }

      return doubleValue * GetNegPow2_(fractionBits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong ConvertSingleToFixedPoint64(float x,
                                                    byte signBits,
                                                    byte integerBits,
                                                    byte fractionBits)
      => ConvertDoubleToFixedPoint64(x, signBits, integerBits, fractionBits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertUNormToDouble(ulong x, byte bits) {
      var max = bits >= 64 ? ulong.MaxValue : (1UL << bits) - 1;
      return max == 0 ? 0.0 : x / (double) max;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ConvertUNormToSingle(uint x, byte bits)
      => (float) ConvertUNormToDouble(x, bits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ConvertUNormToSingle(ulong x, byte bits)
      => (float) ConvertUNormToDouble(x, bits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong ConvertDoubleToUNorm64(double x, byte bits) {
      if (bits == 0 || bits > 64) {
        throw new ArgumentOutOfRangeException(
            nameof(bits),
            bits,
            "Bit count must be between 1 and 64.");
      }
      if (double.IsNaN(x)) {
        return 0UL;
      }
      var clamped = Math.Min(Math.Max(x, 0.0), 1.0);
      var max = bits >= 64 ? ulong.MaxValue : (1UL << bits) - 1;
      var scaled = clamped * max;
      return scaled >= 18446744073709551615.0
          ? ulong.MaxValue
          : (ulong) Math.Round(scaled);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint ConvertSingleToUNorm(float x, byte bits)
      => (uint) ConvertDoubleToUNorm64(x, bits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double ConvertSNormToDouble(ulong x, byte bits) {
      if (bits == 0 || bits > 64) {
        throw new ArgumentOutOfRangeException(
            nameof(bits),
            bits,
            "Bit count must be between 1 and 64.");
      }
      var signMask = 1UL << (bits - 1);
      var signed = (x & signMask) != 0
          ? unchecked((long) (x | ~(signMask - 1)))
          : unchecked((long) x);
      var maxPos = (double) (signMask - 1);
      return maxPos <= 0.0 ? -1.0 : Math.Max(signed / maxPos, -1.0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ConvertSNormToSingle(uint x, byte bits)
      => (float) ConvertSNormToDouble(x, bits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ConvertSNormToSingle(ulong x, byte bits)
      => (float) ConvertSNormToDouble(x, bits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong ConvertDoubleToSNorm64(double x, byte bits) {
      if (bits == 0 || bits > 64) {
        throw new ArgumentOutOfRangeException(
            nameof(bits),
            bits,
            "Bit count must be between 1 and 64.");
      }
      if (double.IsNaN(x)) {
        return 0UL;
      }
      if (bits == 1) {
        return x < 0.0 ? 1UL : 0UL;
      }
      var clamped = Math.Min(Math.Max(x, -1.0), 1.0);
      if (bits == 64) {
        if (clamped >= 1.0) {
          return unchecked((ulong) long.MaxValue);
        }
        if (clamped <= -1.0) {
          return unchecked((ulong) -long.MaxValue);
        }
        var scaled64 = Math.Round(clamped * (double) long.MaxValue);
        if (scaled64 >= 9223372036854775808.0) {
          return unchecked((ulong) long.MaxValue);
        }
        return unchecked((ulong) (long) scaled64);
      }
      var maxPos = (double) ((1UL << (bits - 1)) - 1);
      var signed = (long) Math.Round(clamped * maxPos);
      return unchecked((ulong) signed) & CreateMask64(bits);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint ConvertSingleToSNorm(float x, byte bits)
      => (uint) ConvertDoubleToSNorm64(x, bits);
  }
}