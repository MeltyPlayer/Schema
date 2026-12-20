using System;
using System.Runtime.CompilerServices;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Matches(string match) {
    if (match.Length == 0) {
      return !this.Eof;
    }

    var window = this.impl_.EnsureContiguousWindow(match.Length);
    if (window.Length >= match.Length &&
        window.Slice(0, match.Length).SequenceEqual(match.AsSpan())) {
      this.ConsumeWindowChars_(window.Slice(0, match.Length));
      return true;
    }

    return false;
  }

  public string ReadUpToStartOfTerminator(string terminator) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToStringSpan_(terminator, false, ref sb, out var direct)
          ? direct.ToString()
          : sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  public string ReadUpToAndPastTerminator(string terminator) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToStringSpan_(terminator, true, ref sb, out var direct)
          ? direct.ToString()
          : sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  internal bool ReadUpToStringSpan_(
      string terminator,
      bool consumeTerminator,
      scoped ref ValueStringBuilder sb,
      out ReadOnlySpan<char> directSpan) {
    if (terminator.Length == 0) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    if (terminator.Length == 1) {
      return this.ReadUpToCharSpan_(
          terminator[0],
          consumeTerminator,
          ref sb,
          out directSpan);
    }

    var window = this.impl_.EnsureContiguousWindow(terminator.Length);
    if (window.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    var termSpan = terminator.AsSpan();
    var idx = window.IndexOf(termSpan, StringComparison.Ordinal);
    if (idx >= 0) {
      directSpan = window.Slice(0, idx);
      this.ConsumeWindowChars_(
          window.Slice(0, idx + (consumeTerminator ? terminator.Length : 0)));
      return true;
    }

    while (!window.IsEmpty) {
      var found = window.IndexOf(termSpan, StringComparison.Ordinal);
      if (found >= 0) {
        sb.Append(window.Slice(0, found));
        this.ConsumeWindowChars_(
            window.Slice(
                0,
                found + (consumeTerminator ? terminator.Length : 0)));
        break;
      }

      if (window.Length >= terminator.Length) {
        var safeLen = window.Length - (terminator.Length - 1);
        sb.Append(window.Slice(0, safeLen));
        this.ConsumeWindowChars_(window.Slice(0, safeLen));
        window = this.impl_.EnsureContiguousWindow(terminator.Length);
        if (window.Length < terminator.Length) {
          // Near EOF and not enough chars left to match terminator
          sb.Append(window);
          this.ConsumeWindowChars_(window);
          break;
        }
      } else {
        sb.Append(window);
        this.ConsumeWindowChars_(window);
        break;
      }
    }

    directSpan = default;
    return false;
  }

  public void SkipUpToStartOfTerminator(string terminator)
    => this.SkipUpToStringImpl_(terminator, false);

  public void SkipUpToAndPastTerminator(string terminator)
    => this.SkipUpToStringImpl_(terminator, true);

  private void SkipUpToStringImpl_(string terminator, bool consumeTerminator) {
    if (terminator.Length == 0) {
      return;
    }

    var termSpan = terminator.AsSpan();
    while (true) {
      var window = this.impl_.EnsureContiguousWindow(terminator.Length);
      if (window.IsEmpty) {
        return;
      }

      var found = window.IndexOf(termSpan, StringComparison.Ordinal);
      if (found >= 0) {
        this.ConsumeWindowChars_(
            window.Slice(
                0,
                found + (consumeTerminator ? terminator.Length : 0)));
        return;
      }

      if (window.Length >= terminator.Length) {
        var safeLen = window.Length - (terminator.Length - 1);
        this.ConsumeWindowChars_(window.Slice(0, safeLen));
        window = this.impl_.EnsureContiguousWindow(terminator.Length);
        if (window.Length < terminator.Length) {
          this.ConsumeWindowChars_(window);
          return;
        }
      } else {
        this.ConsumeWindowChars_(window);
        return;
      }
    }
  }

  public string ReadWhile(string match) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);

    while (!this.Eof && this.Matches(match)) {
      sb.Append(match);
    }

    return sb.ToString();
  }

  public void SkipManyIfPresent(string match) {
    if (match.Length == 0) {
      return;
    }

    while (!this.Eof && this.Matches(match)) { }
  }

  public void SkipOnceIfPresent(string match) => this.Matches(match);
}