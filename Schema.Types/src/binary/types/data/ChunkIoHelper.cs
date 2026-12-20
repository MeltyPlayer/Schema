using System;
using System.IO;


namespace schema.binary.types.data;

internal static class ChunkIoHelper {
  public static void ValidateIncludedHeaderBytes(int includedHeaderBytes) {
    if (includedHeaderBytes < 0) {
      throw new ArgumentOutOfRangeException(
          nameof(includedHeaderBytes),
          includedHeaderBytes,
          "Included header byte count cannot be negative.");
    }
  }

  public static byte[]? TryBuildNonZeroAsciiBytes(string magic) {
    if (magic.Length == 0) {
      return [];
    }

    var bytes = new byte[magic.Length];
    for (var i = 0; i < magic.Length; ++i) {
      var c = magic[i];
      if (c == '\0' || c > '\x7f') {
        return null;
      }

      bytes[i] = (byte) c;
    }

    return bytes;
  }

  public static long BeginChunkScopedRead(
      IBinaryReader br,
      long storedSize,
      int includedHeaderBytes) {
    ValidateIncludedHeaderBytes(includedHeaderBytes);
    var useSize = storedSize - includedHeaderBytes;
    if (useSize < 0) {
      throw new InvalidDataException(
          $"Adjusted chunk size ({useSize}) cannot be negative.");
    }

    return br.BeginScopedRead(useSize);
  }

  public static void EndChunkScopedRead(IBinaryReader br, long scopedEnd) {
    br.EndScopedRead();
    br.Position = scopedEnd;
  }

  public static long ComputeAdjustedWrittenSize(
      long writtenSize,
      int includedHeaderBytes) {
    ValidateIncludedHeaderBytes(includedHeaderBytes);
    var adjustedSizeLong = checked(writtenSize + includedHeaderBytes);
    if (adjustedSizeLong < 0) {
      throw new InvalidDataException(
          $"Adjusted chunk size ({adjustedSizeLong}) cannot be negative.");
    }

    return adjustedSizeLong;
  }

  public static void ReadScopedPayload(
      IBinaryReader br,
      long storedSize,
      int includedHeaderBytes,
      Action<IBinaryReader, long> readPayload) {
    ValidateIncludedHeaderBytes(includedHeaderBytes);
    var useSize = storedSize - includedHeaderBytes;
    if (useSize < 0) {
      throw new InvalidDataException(
          $"Adjusted chunk size ({useSize}) cannot be negative.");
    }

    var scopedEnd = br.BeginScopedRead(useSize);
    try {
      readPayload(br, useSize);
    } finally {
      EndChunkScopedRead(br, scopedEnd);
    }
  }

  public static long WritePatchedPayload(
      IBinaryWriter bw,
      IntegerType sizeType,
      string sizeMemberName,
      string dataMemberName,
      int includedHeaderBytes,
      Action writePayload,
      Action<IBinaryWriter>? writePrefix = null) {
    ValidateIncludedHeaderBytes(includedHeaderBytes);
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

