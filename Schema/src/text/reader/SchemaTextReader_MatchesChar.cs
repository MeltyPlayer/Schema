using System;
using System.Runtime.CompilerServices;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Matches(char match) {
    if (this.impl_.TryPeekChar(out var next) && next == match) {
      this.impl_.AdvanceChars(1);
      return true;
    }

    return false;
  }

  public string ReadUpToStartOfTerminator(char terminator) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToCharSpan_(terminator, false, ref sb, out var direct)
          ? direct.ToString()
          : sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  public string ReadUpToAndPastTerminator(char terminator) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToCharSpan_(terminator, true, ref sb, out var direct)
          ? direct.ToString()
          : sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  internal bool TryReadUpToCharDirect_(
      char terminator,
      bool consumeTerminator,
      out ReadOnlySpan<char> directSpan) {
    var window = this.impl_.EnsureWindow();
    if (window.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    var idx = window.IndexOf(terminator);
    if (idx >= 0) {
      directSpan = window.Slice(0, idx);
      this.ConsumeWindowChars_(
          window.Slice(0, idx + (consumeTerminator ? 1 : 0)));
      return true;
    }

    directSpan = default;
    return false;
  }

  internal bool ReadUpToCharSpan_(
      char terminator,
      bool consumeTerminator,
      scoped ref ValueStringBuilder sb,
      out ReadOnlySpan<char> directSpan) {
    var window = this.impl_.EnsureWindow();
    if (window.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    var idx = window.IndexOf(terminator);
    if (idx >= 0) {
      directSpan = window.Slice(0, idx);
      this.ConsumeWindowChars_(
          window.Slice(0, idx + (consumeTerminator ? 1 : 0)));
      return true;
    }

    while (!window.IsEmpty) {
      var found = window.IndexOf(terminator);
      if (found >= 0) {
        var prefix = window.Slice(0, found);
        sb.Append(prefix);
        this.ConsumeWindowChars_(
            window.Slice(0, found + (consumeTerminator ? 1 : 0)));
        break;
      }

      sb.Append(window);
      this.ConsumeWindowChars_(window);
      window = this.impl_.EnsureWindow();
    }

    directSpan = default;
    return false;
  }

  public void SkipUpToStartOfTerminator(char terminator)
    => this.SkipUpToCharImpl_(terminator, false);

  public void SkipUpToAndPastTerminator(char terminator)
    => this.SkipUpToCharImpl_(terminator, true);

  private void SkipUpToCharImpl_(char terminator, bool consumeTerminator) {
    while (true) {
      var window = this.impl_.EnsureWindow();
      if (window.IsEmpty) {
        return;
      }

      var idx = window.IndexOf(terminator);
      if (idx >= 0) {
        this.ConsumeWindowChars_(
            window.Slice(0, idx + (consumeTerminator ? 1 : 0)));
        return;
      }

      this.ConsumeWindowChars_(window);
    }
  }

  public string ReadWhile(char matches) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);
    while (true) {
      var window = this.impl_.EnsureWindow();
      if (window.IsEmpty) {
        break;
      }

      var len = CountMatchingCharPrefix_(window, matches);
      if (len == 0) {
        break;
      }

      var slice = window.Slice(0, len);
      sb.Append(slice);
      this.ConsumeWindowChars_(slice);
      if (len < window.Length) {
        break;
      }
    }

    return sb.ToString();
  }

  public void SkipManyIfPresent(char matches) {
    while (true) {
      var window = this.impl_.EnsureWindow();
      if (window.IsEmpty) {
        return;
      }

      var len = CountMatchingCharPrefix_(window, matches);
      if (len == 0) {
        return;
      }

      this.ConsumeWindowChars_(window.Slice(0, len));
      if (len < window.Length) {
        return;
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int CountMatchingCharPrefix_(
      ReadOnlySpan<char> window,
      char match) {
#if NET8_0_OR_GREATER
    var idx = window.IndexOfAnyExcept(match);
    return idx < 0 ? window.Length : idx;
#else
    var i = 0;
    while (i < window.Length && window[i] == match) {
      ++i;
    }
    return i;
#endif
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SkipOnceIfPresent(char matches) => this.Matches(matches);
}