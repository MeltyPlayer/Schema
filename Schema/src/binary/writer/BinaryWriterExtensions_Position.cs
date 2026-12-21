using System;
using System.Runtime.CompilerServices;

using schema.util.asserts;


namespace schema.binary;

public static partial class BinaryWriterExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WritePaddingToContainerOffset(
      this IBinaryWriter bw,
      long containerStartPos,
      long targetContainerOffset,
      byte fillByte = 0) {
    Asserts.True(
        targetContainerOffset >= 0,
        "[SkipToPosition] or [FixedSize] target offset must be non-negative.");
    var targetPos = containerStartPos + targetContainerOffset;
    var delta = targetPos - bw.GetLocalPosition();
    Asserts.True(
        delta >= 0,
        "Cannot pad backwards past current position with [SkipToPosition] or [FixedSize].");
    while (delta > 0) {
      var chunk = (uint) Math.Min(delta, uint.MaxValue);
      if (fillByte == 0) {
        bw.WriteZeros(chunk);
      } else {
        bw.WriteRepeated(fillByte, chunk);
      }
      delta -= chunk;
    }
  }
}

