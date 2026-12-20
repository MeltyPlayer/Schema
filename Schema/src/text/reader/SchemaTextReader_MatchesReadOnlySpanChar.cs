using System;
#if NET8_0_OR_GREATER
using System.Buffers;
#endif
using System.Runtime.CompilerServices;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Matches(out char match, ReadOnlySpan<char> matches) {
    if (this.impl_.TryPeekChar(out var next) && matches.IndexOf(next) >= 0) {
      this.impl_.AdvanceChars(1);
      match = next;
      return true;
    }

    match = default;
    return false;
  }

  public string ReadUpToStartOfTerminator(ReadOnlySpan<char> terminators) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToAnyCharSpan_(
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

  public string ReadUpToAndPastTerminator(ReadOnlySpan<char> terminators) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      return this.ReadUpToAnyCharSpan_(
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

  internal bool TryReadUpToAnyCharDirect_(
      ReadOnlySpan<char> terminators,
      bool consumeTerminator,
      out ReadOnlySpan<char> directSpan) {
    var window = this.impl_.EnsureWindow();
    if (window.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    if (terminators.IsEmpty) {
      if (this.impl_.IsWindowAtEndOfStream) {
        directSpan = window;
        this.ConsumeWindowChars_(window);
        return true;
      }

      directSpan = default;
      return false;
    }

    var idx = window.IndexOfAny(terminators);
    if (idx >= 0) {
      directSpan = window.Slice(0, idx);
      this.ConsumeWindowChars_(
          window.Slice(0, idx + (consumeTerminator ? 1 : 0)));
      return true;
    }

    directSpan = default;
    return false;
  }

  internal bool ReadUpToAnyCharSpan_(
      scoped ReadOnlySpan<char> terminators,
      bool consumeTerminator,
      scoped ref ValueStringBuilder sb,
      out ReadOnlySpan<char> directSpan) {
    var window = this.impl_.EnsureWindow();
    if (window.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    if (terminators.IsEmpty) {
      return this.ReadRemainderSpan_(ref sb, out directSpan);
    }

    var idx = window.IndexOfAny(terminators);
    if (idx >= 0) {
      directSpan = window.Slice(0, idx);
      this.ConsumeWindowChars_(
          window.Slice(0, idx + (consumeTerminator ? 1 : 0)));
      return true;
    }

    while (!window.IsEmpty) {
      var found = window.IndexOfAny(terminators);
      if (found >= 0) {
        sb.Append(window.Slice(0, found));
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

  private bool ReadRemainderSpan_(
      scoped ref ValueStringBuilder sb,
      out ReadOnlySpan<char> directSpan) {
    var first = this.impl_.EnsureWindow();
    if (first.IsEmpty) {
      directSpan = ReadOnlySpan<char>.Empty;
      return true;
    }

    if (this.impl_.IsWindowAtEndOfStream) {
      this.ConsumeWindowChars_(first);
      directSpan = first;
      return true;
    }

    sb.Append(first);
    this.ConsumeWindowChars_(first);
    var next = this.impl_.EnsureWindow();
    while (!next.IsEmpty) {
      sb.Append(next);
      this.ConsumeWindowChars_(next);
      next = this.impl_.EnsureWindow();
    }

    directSpan = default;
    return false;
  }

  public void SkipUpToStartOfTerminator(ReadOnlySpan<char> terminators)
    => this.SkipUpToAnyCharImpl_(terminators, false);

  public void SkipUpToAndPastTerminator(ReadOnlySpan<char> terminators)
    => this.SkipUpToAnyCharImpl_(terminators, true);

  private void SkipUpToAnyCharImpl_(
      ReadOnlySpan<char> terminators,
      bool consumeTerminator) {
    if (terminators.IsEmpty) {
      while (true) {
        var window = this.impl_.EnsureWindow();
        if (window.IsEmpty) {
          return;
        }
        this.ConsumeWindowChars_(window);
      }
    }

    while (true) {
      var window = this.impl_.EnsureWindow();
      if (window.IsEmpty) {
        return;
      }

      var idx = window.IndexOfAny(terminators);
      if (idx >= 0) {
        this.ConsumeWindowChars_(
            window.Slice(0, idx + (consumeTerminator ? 1 : 0)));
        return;
      }

      this.ConsumeWindowChars_(window);
    }
  }

  public string ReadWhile(ReadOnlySpan<char> matches) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.ReadWhileImpl_(ref sb, matches);
      return sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void ReadWhileImpl_(
      ref ValueStringBuilder sb,
      ReadOnlySpan<char> matches) {
    while (true) {
      var window = this.impl_.EnsureWindow();
      if (window.IsEmpty) {
        break;
      }

      var len = CountMatchingAnyCharPrefix_(window, matches);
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
  }

  public void SkipManyIfPresent(ReadOnlySpan<char> matches) {
#if NET8_0_OR_GREATER
    if (matches == TextReaderConstants.TERMINATORS.AsSpan()) {
      this.SkipManyWithSearchValues_(TextReaderConstants.TERMINATOR_SEARCH_VALUES);
      return;
    }
    if (matches == TextReaderConstants.WHITESPACE_CHARS.AsSpan()) {
      this.SkipManyWithSearchValues_(TextReaderConstants.WHITESPACE_SEARCH_VALUES);
      return;
    }
#endif
    while (true) {
      var window = this.impl_.EnsureWindow();
      if (window.IsEmpty) {
        return;
      }

      var len = CountMatchingAnyCharPrefix_(window, matches);
      if (len == 0) {
        return;
      }

      this.ConsumeWindowChars_(window.Slice(0, len));
      if (len < window.Length) {
        return;
      }
    }
  }

#if NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void SkipManyWithSearchValues_(SearchValues<char> matches) {
    while (true) {
      var window = this.impl_.EnsureWindow();
      if (window.IsEmpty) {
        return;
      }

      var idx = window.IndexOfAnyExcept(matches);
      var len = idx < 0 ? window.Length : idx;
      if (len == 0) {
        return;
      }

      this.ConsumeWindowChars_(window.Slice(0, len));
      if (len < window.Length) {
        return;
      }
    }
  }
#endif

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int CountMatchingAnyCharPrefix_(
      ReadOnlySpan<char> window,
      ReadOnlySpan<char> matches) {
#if NET8_0_OR_GREATER
    var idx = window.IndexOfAnyExcept(matches);
    return idx < 0 ? window.Length : idx;
#else
    var i = 0;
    while (i < window.Length && matches.IndexOf(window[i]) >= 0) {
      ++i;
    }
    return i;
#endif
  }

  public void SkipOnceIfPresent(ReadOnlySpan<char> matches)
    => this.Matches(out _, matches);
}