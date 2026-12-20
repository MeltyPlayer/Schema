using System;
using System.Runtime.CompilerServices;

namespace schema.binary;

/// <summary>
///   Zero-allocation helpers for reading and decoding fixed-length ASCII switch tags.
/// </summary>
public static class SchemaBinaryTagHelper {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static uint ReadPackedAsciiTag32(IBinaryReader br, int count) {
    if (count < 0 || count > 4) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          count,
          "ASCII tag byte count must be between 0 and 4.");
    }
    if (count == 0) {
      return 0;
    }

    Span<byte> buf = stackalloc byte[count];
    br.ReadBytes(buf);
    var zeroIdx = buf.IndexOf((byte) 0);
    if (zeroIdx >= 0) {
      buf = buf.Slice(0, zeroIdx);
    }

    uint key = 0;
    for (var i = 0; i < buf.Length; ++i) {
      key |= (uint) buf[i] << (i << 3);
    }
    return key;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ulong ReadPackedAsciiTag64(IBinaryReader br, int count) {
    if (count < 0 || count > 8) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          count,
          "ASCII tag byte count must be between 0 and 8.");
    }
    if (count == 0) {
      return 0;
    }

    Span<byte> buf = stackalloc byte[count];
    br.ReadBytes(buf);
    var zeroIdx = buf.IndexOf((byte) 0);
    if (zeroIdx >= 0) {
      buf = buf.Slice(0, zeroIdx);
    }

    ulong key = 0;
    for (var i = 0; i < buf.Length; ++i) {
      key |= (ulong) buf[i] << (i << 3);
    }
    return key;
  }

  public static string UnpackAsciiTag32(uint key) {
    if (key == 0) {
      return string.Empty;
    }

    var len = 0;
    var tmp = key;
    while (tmp != 0 && len < 4) {
      ++len;
      tmp >>= 8;
    }

#if NET8_0_OR_GREATER
    return string.Create(
        len,
        key,
        static (chars, state) => {
          for (var i = 0; i < chars.Length; ++i) {
            chars[i] = (char) ((state >> (i << 3)) & 0xFFu);
          }
        });
#else
    unsafe {
      char* chars = stackalloc char[4];
      for (var i = 0; i < len; ++i) {
        chars[i] = (char) ((key >> (i << 3)) & 0xFFu);
      }
      return new string(chars, 0, len);
    }
#endif
  }

  public static string UnpackAsciiTag64(ulong key) {
    if (key == 0) {
      return string.Empty;
    }

    var len = 0;
    var tmp = key;
    while (tmp != 0 && len < 8) {
      ++len;
      tmp >>= 8;
    }

#if NET8_0_OR_GREATER
    return string.Create(
        len,
        key,
        static (chars, state) => {
          for (var i = 0; i < chars.Length; ++i) {
            chars[i] = (char) ((state >> (i << 3)) & 0xFFUL);
          }
        });
#else
    unsafe {
      char* chars = stackalloc char[8];
      for (var i = 0; i < len; ++i) {
        chars[i] = (char) ((key >> (i << 3)) & 0xFFUL);
      }
      return new string(chars, 0, len);
    }
#endif
  }
}

