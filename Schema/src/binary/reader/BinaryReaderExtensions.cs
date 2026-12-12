using System.Runtime.CompilerServices;

namespace schema.binary;

public static partial class BinaryReaderExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte[] ReadToEnd(this IBinaryReader br) {
    var remaining = br.Length - br.Position;
    return remaining <= 0 ? [] : br.ReadBytes(remaining);
  }
}