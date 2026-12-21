using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

/// <summary>Computes positive byte alignment padding deltas for binary readers and writers.</summary>
internal static class AlignUtil {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ulong GetAlignmentDelta(long position, uint amount) {
    if (amount == 0) {
      ThrowAlignZero_();
    }
    if (amount == 1) {
      return 0;
    }

    if ((amount & (amount - 1)) == 0) {
      return unchecked((ulong) (-position)) & (amount - 1);
    }

    var rem = position % amount;
    if (rem < 0) {
      rem += amount;
    }
    return rem != 0 ? (ulong) (amount - rem) : 0UL;
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowAlignZero_()
    => throw new ArgumentOutOfRangeException("amount", "Alignment must be positive.");
}

