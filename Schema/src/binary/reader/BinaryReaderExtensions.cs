using System.Runtime.CompilerServices;

namespace schema.binary;

public static partial class BinaryReaderExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte[] ReadToEnd(this IBinaryReader br) {
    if (br is SchemaBinaryReader { IsUnboundedNonSeekableScope_: true } sbr) {
      using var dst = new PooledByteBufferWriter();
      sbr.ReadUnboundedToPooled_(dst);
      return dst.WrittenCount == 0
          ? []
          : dst.WrittenSpan.ToArray();
    }

    var remaining = br.Length - br.Position;
    return remaining <= 0 ? [] : br.ReadBytes(remaining);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void SkipToContainerOffset(
      this IBinaryReader br,
      long containerStartPos,
      long targetContainerOffset,
      byte fillByte = 0) {
    schema.util.asserts.Asserts.True(
        targetContainerOffset >= 0,
        "[SkipToPosition] or [FixedSize] target offset must be non-negative.");
    var targetPos = containerStartPos + targetContainerOffset;
    var delta = targetPos - br.Position;
    schema.util.asserts.Asserts.True(
        delta >= 0,
        "Cannot seek backwards past current position with [SkipToPosition] or [FixedSize].");
    if (delta == 0) {
      return;
    }

    if (br is SchemaBinaryReader sbr) {
      sbr.SkipPadding(delta, fillByte);
      return;
    }

    br.Position = targetPos;
  }
}