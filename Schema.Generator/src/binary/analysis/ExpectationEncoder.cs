using System;
using System.Linq;
using System.Text;

using schema.binary.attributes;

namespace schema.binary.analysis;

internal static class ExpectationEncoder {
  private static readonly Encoding BIG_ENDIAN_UTF32_ =
      new UTF32Encoding(bigEndian: true, byteOrderMark: false);

  public static bool TryGetRawBytes(
      FixedExpectationModel exp,
      out byte[] rawBytes) {
    if (exp.Kind == FixedExpectationKind.BYTES) {
      rawBytes = exp.ExpectedBytes.ToArray();
      return true;
    }

    var success = TryEncodeMagicString_(exp, out rawBytes);
    if (success && exp.MagicReverseBytes) {
      Array.Reverse(rawBytes);
    }
    return success;
  }

  private static bool TryEncodeMagicString_(
      FixedExpectationModel exp,
      out byte[] rawBytes) {
    var text = exp.MagicValue ?? "";
    var nullTerm = exp.MagicNullTerminated;
    switch (exp.MagicEncoding) {
      case TextEncoding.Ascii: {
        foreach (var ch in text) {
          if (ch > 0x7F) {
            rawBytes = [];
            return false;
          }
        }
        rawBytes = new byte[text.Length + (nullTerm ? 1 : 0)];
        for (var i = 0; i < text.Length; ++i) {
          rawBytes[i] = (byte) text[i];
        }
        return true;
      }
      case TextEncoding.Windows1252: {
        rawBytes = new byte[text.Length + (nullTerm ? 1 : 0)];
        for (var i = 0; i < text.Length; ++i) {
          if (!TryEncodeWindows1252Char_(text[i], out rawBytes[i])) {
            rawBytes = [];
            return false;
          }
        }
        return true;
      }
      case TextEncoding.Utf8:
        return TryEncodeWithTerminator_(Encoding.UTF8, text, nullTerm ? 1 : 0, out rawBytes);
      case TextEncoding.Latin1: {
        foreach (var ch in text) {
          if (ch > 0xFF) {
            rawBytes = [];
            return false;
          }
        }
        rawBytes = new byte[text.Length + (nullTerm ? 1 : 0)];
        for (var i = 0; i < text.Length; ++i) {
          rawBytes[i] = (byte) text[i];
        }
        return true;
      }
      case TextEncoding.Utf16 when exp.StaticEndianness is { } endianness:
        return TryEncodeWithTerminator_(
            endianness == Endianness.BigEndian
                ? Encoding.BigEndianUnicode
                : Encoding.Unicode,
            text,
            nullTerm ? 2 : 0,
            out rawBytes);
      case TextEncoding.Utf32 when exp.StaticEndianness is { } endianness:
        return TryEncodeWithTerminator_(
            endianness == Endianness.BigEndian
                ? BIG_ENDIAN_UTF32_
                : Encoding.UTF32,
            text,
            nullTerm ? 4 : 0,
            out rawBytes);
      default:
        rawBytes = [];
        return false;
    }
  }

  private static bool TryEncodeWithTerminator_(
      Encoding encoding,
      string text,
      int terminatorBytes,
      out byte[] rawBytes) {
    var byteCount = encoding.GetByteCount(text);
    rawBytes = new byte[byteCount + terminatorBytes];
    if (byteCount > 0) {
      encoding.GetBytes(text, 0, text.Length, rawBytes, 0);
    }
    return true;
  }

  private static bool TryEncodeWindows1252Char_(char ch, out byte b) {
    if (ch <= 0x7F || (ch >= 0xA0 && ch <= 0xFF)) {
      b = (byte) ch;
      return true;
    }

    switch (ch) {
      case '\u20AC': b = 0x80; return true;
      case '\u201A': b = 0x82; return true;
      case '\u0192': b = 0x83; return true;
      case '\u201E': b = 0x84; return true;
      case '\u2026': b = 0x85; return true;
      case '\u2020': b = 0x86; return true;
      case '\u2021': b = 0x87; return true;
      case '\u02C6': b = 0x88; return true;
      case '\u2030': b = 0x89; return true;
      case '\u0160': b = 0x8A; return true;
      case '\u2039': b = 0x8B; return true;
      case '\u0152': b = 0x8C; return true;
      case '\u017D': b = 0x8E; return true;
      case '\u2018': b = 0x91; return true;
      case '\u2019': b = 0x92; return true;
      case '\u201C': b = 0x93; return true;
      case '\u201D': b = 0x94; return true;
      case '\u2022': b = 0x95; return true;
      case '\u2013': b = 0x96; return true;
      case '\u2014': b = 0x97; return true;
      case '\u02DC': b = 0x98; return true;
      case '\u2122': b = 0x99; return true;
      case '\u0161': b = 0x9A; return true;
      case '\u203A': b = 0x9B; return true;
      case '\u0153': b = 0x9C; return true;
      case '\u017E': b = 0x9E; return true;
      case '\u0178': b = 0x9F; return true;
      default:
        b = 0;
        return false;
    }
  }
}

