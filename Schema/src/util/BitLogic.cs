using System;
using System.Runtime.CompilerServices;

namespace schema.util {
  public static class BitLogic {
    private static readonly double[] NEG_POW2_ = CreateNegPow2_();
    private static readonly double[] POS_POW2_ = CreatePosPow2_();

    private static double[] CreateNegPow2_() {
      var arr = new double[65];
      arr[0] = 1.0;
      for (var i = 1; i < arr.Length; ++i) {
        arr[i] = arr[i - 1] * 0.5;
      }
      return arr;
    }

    private static double[] CreatePosPow2_() {
      var arr = new double[65];
      arr[0] = 1.0;
      for (var i = 1; i < arr.Length; ++i) {
        arr[i] = arr[i - 1] * 2.0;
      }
      return arr;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double GetNegPow2_(byte exponent)
      => exponent < NEG_POW2_.Length
          ? NEG_POW2_[exponent]
          : Math.Pow(0.5, exponent);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static double GetPosPow2_(byte exponent)
      => exponent < POS_POW2_.Length
          ? POS_POW2_[exponent]
          : Math.Pow(2.0, exponent);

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
      var scaled = x * GetPosPow2_(fractionBits);
      var raw = signBits == 0 && scaled >= 0
          ? (scaled >= 18446744073709551616.0 ? ulong.MaxValue : (ulong) scaled)
          : unchecked((ulong) (long) scaled);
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
  }
}