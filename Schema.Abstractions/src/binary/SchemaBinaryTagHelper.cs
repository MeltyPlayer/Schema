using System;
using System.Runtime.CompilerServices;

namespace schema.binary;

/// <summary>
///   Zero-allocation helpers for reading and decoding fixed-length ASCII switch tags.
/// </summary>
public static class SchemaBinaryTagHelper {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static uint ReadPackedAsciiTag32(IBinaryReader br, int count)
    => ReadPackedAsciiTag32(br, count, reverseBytes: false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static uint ReadPackedAsciiTag32(
      IBinaryReader br,
      int count,
      bool reverseBytes) {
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
    if (reverseBytes) {
      buf.Reverse();
    }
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
  public static ulong ReadPackedAsciiTag64(IBinaryReader br, int count)
    => ReadPackedAsciiTag64(br, count, reverseBytes: false);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ulong ReadPackedAsciiTag64(
      IBinaryReader br,
      int count,
      bool reverseBytes) {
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
    if (reverseBytes) {
      buf.Reverse();
    }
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

  public static string ReadReversedString(IBinaryReader br, int count) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          count,
          "Tag byte count must be non-negative.");
    }
    if (count == 0) {
      return string.Empty;
    }

    Span<byte> buf = count <= 64 ? stackalloc byte[count] : new byte[count];
    br.ReadBytes(buf);
    buf.Reverse();
    var zeroIdx = buf.IndexOf((byte) 0);
    if (zeroIdx >= 0) {
      buf = buf.Slice(0, zeroIdx);
    }
    if (buf.IsEmpty) {
      return string.Empty;
    }

#if NET8_0_OR_GREATER
    unsafe {
      fixed (byte* ptr = buf) {
        return string.Create(
            buf.Length,
            ((nint) ptr, buf.Length),
            static (chars, state) => {
              var p = (byte*) state.Item1;
              for (var i = 0; i < state.Length; ++i) {
                chars[i] = (char) p[i];
              }
            });
      }
    }
#else
    char[] chars = new char[buf.Length];
    for (var i = 0; i < buf.Length; ++i) {
      chars[i] = (char) buf[i];
    }
    return new string(chars);
#endif
  }

  public static void WriteReversedString(
      IBinaryWriter bw,
      string? value,
      int count) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          count,
          "Tag byte count must be non-negative.");
    }
    if (count == 0) {
      return;
    }

    Span<byte> buf = count <= 64 ? stackalloc byte[count] : new byte[count];
    buf.Clear();
    if (value is { Length: > 0 }) {
      var copyLen = Math.Min(value.Length, count);
      for (var i = 0; i < copyLen; ++i) {
        buf[i] = (byte) value[i];
      }
    }
    buf.Reverse();
    bw.WriteBytes(buf);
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

