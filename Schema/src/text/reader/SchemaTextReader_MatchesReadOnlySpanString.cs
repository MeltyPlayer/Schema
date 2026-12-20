using System;
using System.Runtime.CompilerServices;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public bool Matches(out string text, ReadOnlySpan<string> matches) {
    var maxLength = 0;
    for (var i = 0; i < matches.Length; ++i) {
      maxLength = Math.Max(maxLength, matches[i].Length);
    }

    if (maxLength == 0) {
      if (!this.Eof && matches.Length > 0) {
        text = string.Empty;
        return true;
      }
      text = string.Empty;
      return false;
    }

    var window = this.impl_.EnsureContiguousWindow(maxLength);
    if (window.IsEmpty) {
      text = string.Empty;
      return false;
    }

    for (var i = 0; i < matches.Length; ++i) {
      var match = matches[i];
      if (match.Length <= window.Length &&
          window.Slice(0, match.Length).SequenceEqual(match.AsSpan())) {
        this.ConsumeWindowChars_(window.Slice(0, match.Length));
        text = match;
        return true;
      }
    }

    text = string.Empty;
    return false;
  }

  public string ReadUpToStartOfTerminator(ReadOnlySpan<string> terminators) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToAnyStringSpan_(
                 terminators,
                 false,
                 ref sb,
                 out var direct)
          ? direct.ToString()
          : sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  public string ReadUpToAndPastTerminator(ReadOnlySpan<string> terminators) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToAnyStringSpan_(
                 terminators,
                 true,
                 ref sb,
                 out var direct)
          ? direct.ToString()
          : sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  internal bool TryReadUpToAnyStringDirect_(
      ReadOnlySpan<string> terminators,
      bool consumeTerminator,
      out ReadOnlySpan<char> directSpan) {
    if (terminators.IsEmpty) {
      var remainderWindow = this.impl_.EnsureWindow();
      if (remainderWindow.IsEmpty || this.impl_.IsWindowAtEndOfStream) {
        directSpan = remainderWindow;
        this.ConsumeWindowChars_(remainderWindow);
        return true;
      }

      directSpan = default;
      return false;
    }

    var maxLength = 0;
    for (var i = 0; i < terminators.Length; ++i) {
      var len = terminators[i].Length;
      if (len == 0) {
        directSpan = ReadOnlySpan<char>.Empty;
        return true;
      }
      if (len > maxLength) {
        maxLength = len;
      }
    }

    Span<char> firstChars = terminators.Length <= 32
        ? stackalloc char[terminators.Length]
        : new char[terminators.Length];
    for (var i = 0; i < terminators.Length; ++i) {
      firstChars[i] = terminators[i][0];
    }

    var window = this.impl_.EnsureContiguousWindow(maxLength);
    if (window.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    if (TryFindFirstStringMatch_(
            window,
            terminators,
            firstChars,
            maxLength,
            out var matchIdx,
            out var matchedLen,
            out _)) {
      directSpan = window.Slice(0, matchIdx);
      this.ConsumeWindowChars_(
          window.Slice(0, matchIdx + (consumeTerminator ? matchedLen : 0)));
      return true;
    }

    directSpan = default;
    return false;
  }

  internal bool ReadUpToAnyStringSpan_(
      scoped ReadOnlySpan<string> terminators,
      bool consumeTerminator,
      scoped ref ValueStringBuilder sb,
      out ReadOnlySpan<char> directSpan) {
    if (terminators.IsEmpty) {
      return this.ReadRemainderSpan_(ref sb, out directSpan);
    }

    var maxLength = 0;
    for (var i = 0; i < terminators.Length; ++i) {
      var len = terminators[i].Length;
      if (len == 0) {
        directSpan = ReadOnlySpan<char>.Empty;
        return true;
      }
      if (len > maxLength) {
        maxLength = len;
      }
    }

    Span<char> firstChars = terminators.Length <= 32
        ? stackalloc char[terminators.Length]
        : new char[terminators.Length];
    for (var i = 0; i < terminators.Length; ++i) {
      firstChars[i] = terminators[i][0];
    }

    var window = this.impl_.EnsureContiguousWindow(maxLength);
    if (window.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    if (TryFindFirstStringMatch_(
            window,
            terminators,
            firstChars,
            maxLength,
            out var matchIdx,
            out var matchedLen,
            out _)) {
      directSpan = window.Slice(0, matchIdx);
      this.ConsumeWindowChars_(
          window.Slice(0, matchIdx + (consumeTerminator ? matchedLen : 0)));
      return true;
    }

    while (!window.IsEmpty) {
      if (TryFindFirstStringMatch_(
              window,
              terminators,
              firstChars,
              maxLength,
              out var foundIdx,
              out var foundLen,
              out var needMoreChars)) {
        sb.Append(window.Slice(0, foundIdx));
        this.ConsumeWindowChars_(
            window.Slice(0, foundIdx + (consumeTerminator ? foundLen : 0)));
        break;
      }

      if (needMoreChars) {
        var safeLen = Math.Max(0, window.Length - (maxLength - 1));
        if (safeLen > 0) {
          sb.Append(window.Slice(0, safeLen));
          this.ConsumeWindowChars_(window.Slice(0, safeLen));
        }

        var nextWindow = this.impl_.EnsureContiguousWindow(maxLength);
        if (nextWindow.Length == window.Length - safeLen && nextWindow.Length < maxLength) {
          // Hit EOF with no full match; consume remainder char-by-char checked against terminators.
          var finalMatched = false;
          for (var pos = 0; pos < nextWindow.Length; ++pos) {
            var tail = nextWindow.Slice(pos);
            for (var t = 0; t < terminators.Length; ++t) {
              var term = terminators[t];
              if (term.Length <= tail.Length &&
                  tail.Slice(0, term.Length).SequenceEqual(term.AsSpan())) {
                sb.Append(nextWindow.Slice(0, pos));
                this.ConsumeWindowChars_(
                    nextWindow.Slice(0, pos + (consumeTerminator ? term.Length : 0)));
                finalMatched = true;
                break;
              }
            }
            if (finalMatched) {
              break;
            }
          }

          if (!finalMatched) {
            sb.Append(nextWindow);
            this.ConsumeWindowChars_(nextWindow);
          }
          break;
        }

        window = nextWindow;
      } else {
        sb.Append(window);
        this.ConsumeWindowChars_(window);
        window = this.impl_.EnsureContiguousWindow(maxLength);
      }
    }

    directSpan = default;
    return false;
  }

  private static bool TryFindFirstStringMatch_(
      ReadOnlySpan<char> window,
      ReadOnlySpan<string> terminators,
      ReadOnlySpan<char> firstChars,
      int maxLength,
      out int matchIndex,
      out int matchedLength,
      out bool needMoreChars) {
    var searchOffset = 0;
    while (searchOffset < window.Length) {
      var rel = window.Slice(searchOffset).IndexOfAny(firstChars);
      if (rel < 0) {
        matchIndex = -1;
        matchedLength = 0;
        needMoreChars = false;
        return false;
      }

      var candidateIdx = searchOffset + rel;
      var rem = window.Length - candidateIdx;
      for (var t = 0; t < terminators.Length; ++t) {
        var term = terminators[t];
        if (term.Length <= rem) {
          if (window.Slice(candidateIdx, term.Length).SequenceEqual(term.AsSpan())) {
            matchIndex = candidateIdx;
            matchedLength = term.Length;
            needMoreChars = false;
            return true;
          }
        } else if (window.Slice(candidateIdx).SequenceEqual(term.AsSpan(0, rem))) {
          // A higher-priority terminator partially matches up to the end of the
          // current window; request more characters before falling back to any
          // shorter terminator listed later in priority order.
          matchIndex = -1;
          matchedLength = 0;
          needMoreChars = true;
          return false;
        }
      }

      searchOffset = candidateIdx + 1;
    }

    matchIndex = -1;
    matchedLength = 0;
    needMoreChars = false;
    return false;
  }

  public string ReadWhile(ReadOnlySpan<string> matches) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);

    while (!this.Eof && this.Matches(out var text, matches)) {
      sb.Append(text);
    }

    return sb.ToString();
  }

  public void SkipManyIfPresent(ReadOnlySpan<string> matches) {
    while (!this.Eof && this.Matches(out _, matches)) { }
  }

  public void SkipOnceIfPresent(ReadOnlySpan<string> matches)
    => this.Matches(out _, matches);
}