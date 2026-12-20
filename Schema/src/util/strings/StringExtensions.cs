using System;
using System.Collections.Generic;

using schema.util.enumerables;


namespace schema.util.strings;

public static class StringExtensions {
  public static ReadOnlySpan<char> TrimNt(this ReadOnlySpan<char> text) {
    var ntIndex = text.IndexOf('\0');
    return ntIndex != -1 ? text.Slice(0, ntIndex) : text;
  }

  public static int IndexOfFirst(
      this string text,
      ReadOnlySpan<string> strings,
      int startIndex) {
    var minIndex = int.MaxValue;
    foreach (var str in strings) {
      var indexOf = text.IndexOf(str, startIndex, StringComparison.Ordinal);
      if (indexOf > -1) {
        minIndex = Math.Min(minIndex, indexOf);
      }
    }

    return minIndex == int.MaxValue ? -1 : minIndex;
  }

  public static int IndexOfFirst(
      this string text,
      ReadOnlySpan<char> chars,
      int startIndex) {
    var rel = text.AsSpan(startIndex).IndexOfAny(chars);
    return rel < 0 ? -1 : startIndex + rel;
  }

  public static IEnumerable<string> SplitViaChar(
      this string text,
      char separator,
      bool includeEmpty) {
    var list = new List<string>();
    var tSpan = text.AsSpan();
    var startIndex = 0;

    while (startIndex <= tSpan.Length) {
      var rel = tSpan.Slice(startIndex).IndexOf(separator);
      var slice = rel < 0 ? tSpan.Slice(startIndex) : tSpan.Slice(startIndex, rel);
      if (includeEmpty || !slice.IsEmpty) {
        list.Add(slice.ToString());
      }
      if (rel < 0) {
        break;
      }
      startIndex += rel + 1;
    }

    return list;
  }

  public static IEnumerable<string> SplitViaChar(
      this string text,
      ReadOnlySpan<char> separators,
      bool includeEmpty) {
    var list = new List<string>();
    var tSpan = text.AsSpan();
    var startIndex = 0;

    while (startIndex <= tSpan.Length) {
      var rel = separators.IsEmpty ? -1 : tSpan.Slice(startIndex).IndexOfAny(separators);
      var slice = rel < 0 ? tSpan.Slice(startIndex) : tSpan.Slice(startIndex, rel);
      if (includeEmpty || !slice.IsEmpty) {
        list.Add(slice.ToString());
      }
      if (rel < 0) {
        break;
      }
      startIndex += rel + 1;
    }

    return list;
  }


  public static IEnumerable<string> SplitViaString(
      this string text,
      string separator,
      bool includeEmpty) {
    if (separator.Length == 0) {
      return text.Yield();
    }

    if (separator.Length == 1) {
      return text.SplitViaChar(separator[0], includeEmpty);
    }

    var list = new List<string>();
    var tSpan = text.AsSpan();
    var sepSpan = separator.AsSpan();
    var startIndex = 0;

    while (startIndex <= tSpan.Length) {
      var rel = tSpan.Slice(startIndex).IndexOf(sepSpan, StringComparison.Ordinal);
      var slice = rel < 0 ? tSpan.Slice(startIndex) : tSpan.Slice(startIndex, rel);
      if (includeEmpty || !slice.IsEmpty) {
        list.Add(slice.ToString());
      }
      if (rel < 0) {
        break;
      }
      startIndex += rel + sepSpan.Length;
    }

    return list;
  }


  public static IEnumerable<string> SplitViaString(
      this string text,
      ReadOnlySpan<string> separators,
      bool includeEmpty) {
    var list = new List<string>();

    var tSpan = text.AsSpan();
    var startIndex = 0;

    for (var i = 0; i < text.Length; ++i) {
      var didMatch = false;
      var longestMatchLength = 0;

      for (var s = 0; s < separators.Length; ++s) {
        var separator = separators[s];
        if (separator.Length == 0) {
          continue;
        }

        if (text.Length - i < separator.Length) {
          continue;
        }

        for (var si = 0; si < separator.Length; ++si) {
          if (text[i + si] != separator[si]) {
            goto DidNotMatchSeparator;
          }
        }

        didMatch = true;
        longestMatchLength = Math.Max(longestMatchLength, separator.Length);

        DidNotMatchSeparator: ;
      }

      if (didMatch) {
        var len = i - startIndex;
        if (includeEmpty || len > 0) {
          list.Add(tSpan.Slice(startIndex, len).ToString());
        }

        i += Math.Max(0, longestMatchLength - 1);
        startIndex = i + 1;
      }
    }

    var lastLen = text.Length - startIndex;
    if (includeEmpty || lastLen > 0) {
      list.Add(tSpan.Slice(startIndex, lastLen).ToString());
    }

    return list;
  }
}