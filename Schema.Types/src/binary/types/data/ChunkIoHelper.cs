using System;
using System.IO;


namespace schema.binary.types.data;

internal static class ChunkIoHelper {
  public static void ReadScopedPayload(
      IBinaryReader br,
      long storedSize,
      int includedHeaderBytes,
      Action<IBinaryReader, long> readPayload) {
    var useSize = storedSize - includedHeaderBytes;
    if (useSize < 0) {
      throw new InvalidDataException(
          $"Adjusted chunk size ({useSize}) cannot be negative.");
    }

    var basePosition = br.Position;
    br.ScopedReadAt(basePosition,
                    useSize,
                    () => readPayload(br, useSize));
    br.Position = basePosition + useSize;
  }

  public static long WritePatchedPayload(
      IBinaryWriter bw,
      IntegerType sizeType,
      string sizeMemberName,
      string dataMemberName,
      int includedHeaderBytes,
      Action writePayload,
      Action<IBinaryWriter>? writePrefix = null) {
    bw.PushContainerScope();
    try {
      writePrefix?.Invoke(bw);

      bw.MarkStartOfMember(sizeMemberName);
      var patch = bw.ReservePatch(sizeType);
      bw.MarkEndOfMember();

      bw.MarkStartOfMember(dataMemberName);
      var writtenSize = bw.ScopedWrite(writePayload);
      bw.MarkEndOfMember();

      var adjustedSizeLong = checked(writtenSize + includedHeaderBytes);
      if (adjustedSizeLong < 0) {
        throw new InvalidDataException(
            $"Adjusted chunk size ({adjustedSizeLong}) cannot be negative.");
      }

      bw.ResolvePatch(patch, adjustedSizeLong);
      return adjustedSizeLong;
    } finally {
      bw.PopContainerScope();
    }
  }
}

