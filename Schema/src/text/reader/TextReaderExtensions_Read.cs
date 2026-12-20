using System;
using System.Collections.Generic;

using schema.util.strings;

namespace schema.text.reader;

public static partial class TextReaderExtensions {
  internal static readonly string[] WORD_TERMINATORS = [
      " ", "\t", "\n", "\r\n", ",", "{", "[", "}", "]", ":"
  ];

  public static string ReadWord(this ITextReader tr) {
    tr.SkipWhitespace();
    return tr.ReadUpToStartOfTerminator(WORD_TERMINATORS);
  }

  public static string ReadRemainder(this ITextReader tr)
    => tr.ReadUpToStartOfTerminator(ReadOnlySpan<char>.Empty);

  public static string[] ReadArguments(
      this ITextReader tr,
      ReadOnlySpan<char> separators,
      ReadOnlySpan<char> terminators) {
    if (tr.Eof) {
      return [];
    }

    var arguments = new List<string>();

    using var sb = new ValueStringBuilder(stackalloc char[256]);
    using var internalWhitespaceSb = new ValueStringBuilder(stackalloc char[64]);

    char? inQuoteType = null;

    while (tr.TryPeekChar(out var c)) {
      if (inQuoteType == null) {
        if (terminators.IndexOf(c) >= 0) {
          break;
        }

        tr.ReadChar();

        if (separators.IndexOf(c) >= 0) {
          arguments.Add(sb.ToString());
          sb.Clear();
          internalWhitespaceSb.Clear();
          continue;
        }

        if (c is ' ' or '\t' or '\n' or '\r') {
          if (sb.Length > 0) {
            internalWhitespaceSb.Append(c);
          }

          continue;
        }
      } else {
        tr.ReadChar();
      }

      if (c is '`' or '\'' or '"') {
        if (inQuoteType == null) {
          inQuoteType = c;
        } else if (inQuoteType == c) {
          inQuoteType = null;
        }
      }

      if (internalWhitespaceSb.Length > 0) {
        sb.Append(internalWhitespaceSb.AsSpan());
        internalWhitespaceSb.Clear();
      }

      sb.Append(c);
    }

    if (sb.Length > 0) {
      arguments.Add(sb.ToString());
    }

    return arguments.ToArray();
  }
}