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
}