using System.Linq;

using schema.binary.attributes;

namespace schema.binary.analysis;

internal static class ExpectationEncoder {
  public static bool TryGetRawBytes(
      FixedExpectationModel exp,
      out byte[] rawBytes) {
    if (exp.Kind == FixedExpectationKind.BYTES) {
      rawBytes = exp.ExpectedBytes.ToArray();
      return true;
    }

    var text = exp.MagicValue ?? "";
    var nullTerm = exp.MagicNullTerminated;
    switch (exp.MagicEncoding) {
      case TextEncoding.Ascii:
      case TextEncoding.Windows1252: {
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
      case TextEncoding.Utf8: {
        var encoded = System.Text.Encoding.UTF8.GetBytes(text);
        if (nullTerm) {
          rawBytes = new byte[encoded.Length + 1];
          System.Array.Copy(encoded, rawBytes, encoded.Length);
        } else {
          rawBytes = encoded;
        }
        return true;
      }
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
      default:
        rawBytes = [];
        return false;
    }
  }
}

