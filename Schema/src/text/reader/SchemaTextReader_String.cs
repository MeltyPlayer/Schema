using System;
using System.Buffers;
using System.Runtime.CompilerServices;

using schema.util.asserts;
using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public void AssertChar(char expectedValue)
    => Asserts.Equal(expectedValue, this.ReadChar());

  public char[] ReadChars(long count) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          count,
          "Character count cannot be negative.");
    }

    var newArray = new char[count];
    this.ReadChars(newArray);
    return newArray;
  }

  public void ReadChars(Span<char> dst) {
    var copied = 0;
    while (copied < dst.Length) {
      var window = this.impl_.EnsureWindow();
      Asserts.False(window.IsEmpty, "Attempted to read past EOF.");
      var toCopy = Math.Min(dst.Length - copied, window.Length);
      var slice = window.Slice(0, toCopy);
      slice.CopyTo(dst.Slice(copied, toCopy));
      this.ConsumeWindowChars_(slice);
      copied += toCopy;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryAssertString(ReadOnlySpan<char> expectedValue) {
    if (expectedValue.IsEmpty) {
      return true;
    }

    var window = this.impl_.EnsureContiguousWindow(expectedValue.Length);
    if (window.Length >= expectedValue.Length &&
        window.Slice(0, expectedValue.Length).SequenceEqual(expectedValue)) {
      this.ConsumeWindowChars_(window.Slice(0, expectedValue.Length));
      return true;
    }

    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertString(string expectedValue) {
    if (this.TryAssertString(expectedValue.AsSpan())) {
      return;
    }

    Asserts.Equal(expectedValue, this.ReadString(expectedValue.Length));
  }

  public void AssertString(ReadOnlySpan<char> expectedValue) {
    if (this.TryAssertString(expectedValue)) {
      return;
    }

    Asserts.Equal(expectedValue.ToString(), this.ReadString(expectedValue.Length));
  }

  public string ReadString(long count) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          count,
          "Character count cannot be negative.");
    }

    if (count == 0) {
      return string.Empty;
    }

    var window = this.impl_.EnsureWindow();
    if (window.Length >= count) {
      var intCount = checked((int) count);
      var slice = window.Slice(0, intCount);
      var str = slice.ToString();
      this.ConsumeWindowChars_(slice);
      return str;
    }

    using var sb = new ValueStringBuilder((int) Math.Min(count, 256));
    var remaining = count;
    while (remaining > 0) {
      window = this.impl_.EnsureWindow();
      Asserts.False(window.IsEmpty, "Attempted to read past EOF.");
      var toCopy = (int) Math.Min(remaining, window.Length);
      var slice = window.Slice(0, toCopy);
      sb.Append(slice);
      this.ConsumeWindowChars_(slice);
      remaining -= toCopy;
    }

    return sb.ToString();
  }

  public string[] ReadStrings(char separator, char terminator) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToCharSpan_(terminator, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return SplitSpanByCharToStrings_(section, separator);
    } finally {
      sb.Dispose();
    }
  }

  public string[] ReadStrings(string separator, string terminator) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToStringSpan_(terminator, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return SplitSpanByStringToStrings_(section, separator);
    } finally {
      sb.Dispose();
    }
  }

  public string[] ReadStrings(ReadOnlySpan<char> separators,
                              ReadOnlySpan<char> terminators) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToAnyCharSpan_(terminators, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return SplitSpanByCharsToStrings_(section, separators);
    } finally {
      sb.Dispose();
    }
  }

  public string[] ReadStrings(ReadOnlySpan<string> separators,
                              ReadOnlySpan<string> terminators) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToAnyStringSpan_(terminators, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return SplitSpanByStringsToStrings_(section, separators);
    } finally {
      sb.Dispose();
    }
  }

  private static string[] SplitSpanByCharToStrings_(
      ReadOnlySpan<char> section,
      char separator) {
    if (section.IsEmpty) {
      return Array.Empty<string>();
    }

    string[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = section.Slice(start).IndexOf(separator);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        EnsureArrayPoolCapacity_(ref buffer, count);
        buffer![count++] = slice.ToString();
        if (rel < 0) {
          break;
        }
        start += rel + 1;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<string>.Shared.Return(buffer, clearArray: true);
      }
    }
  }

  private static string[] SplitSpanByCharsToStrings_(
      ReadOnlySpan<char> section,
      ReadOnlySpan<char> separators) {
    if (section.IsEmpty) {
      return Array.Empty<string>();
    }

    string[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = separators.IsEmpty ? -1 : section.Slice(start).IndexOfAny(separators);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        EnsureArrayPoolCapacity_(ref buffer, count);
        buffer![count++] = slice.ToString();
        if (rel < 0) {
          break;
        }
        start += rel + 1;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<string>.Shared.Return(buffer, clearArray: true);
      }
    }
  }

  private static string[] SplitSpanByStringToStrings_(
      ReadOnlySpan<char> section,
      string separator) {
    if (section.IsEmpty) {
      return Array.Empty<string>();
    }

    if (separator.Length == 0) {
      return [section.ToString()];
    }

    string[]? buffer = null;
    var count = 0;
    var sepSpan = separator.AsSpan();
    try {
      var start = 0;
      while (start <= section.Length) {
        var rel = section.Slice(start).IndexOf(sepSpan, StringComparison.Ordinal);
        var slice = rel < 0 ? section.Slice(start) : section.Slice(start, rel);
        EnsureArrayPoolCapacity_(ref buffer, count);
        buffer![count++] = slice.ToString();
        if (rel < 0) {
          break;
        }
        start += rel + sepSpan.Length;
      }

      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<string>.Shared.Return(buffer, clearArray: true);
      }
    }
  }

  private static string[] SplitSpanByStringsToStrings_(
      ReadOnlySpan<char> section,
      ReadOnlySpan<string> separators) {
    if (section.IsEmpty) {
      return Array.Empty<string>();
    }

    string[]? buffer = null;
    var count = 0;
    try {
      var start = 0;
      for (var i = 0; i < section.Length; ++i) {
        var longestMatch = 0;
        var tail = section.Slice(i);
        for (var s = 0; s < separators.Length; ++s) {
          var sep = separators[s];
          if (sep.Length > 0 &&
              sep.Length > longestMatch &&
              sep.Length <= tail.Length &&
              tail.Slice(0, sep.Length).SequenceEqual(sep.AsSpan())) {
            longestMatch = sep.Length;
          }
        }

        if (longestMatch > 0) {
          EnsureArrayPoolCapacity_(ref buffer, count);
          buffer![count++] = section.Slice(start, i - start).ToString();
          i += longestMatch - 1;
          start = i + 1;
        }
      }

      EnsureArrayPoolCapacity_(ref buffer, count);
      buffer![count++] = section.Slice(start).ToString();
      return FinalizePooledArray_(buffer, count);
    } finally {
      if (buffer != null) {
        ArrayPool<string>.Shared.Return(buffer, clearArray: true);
      }
    }
  }

  public string ReadLine()
    => this.ReadUpToAndPastTerminator(TextReaderConstants.NEWLINE_STRINGS);

  public ReadOnlySpan<char> ReadUpToStartOfTerminatorSpan(
      char terminator,
      Span<char> fallbackBuffer) {
    if (this.TryReadUpToCharDirect_(terminator, false, out var direct)) {
      return direct;
    }

    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.ReadUpToCharSpan_(terminator, false, ref sb, out _);
      if (sb.Length <= fallbackBuffer.Length) {
        sb.AsSpan().CopyTo(fallbackBuffer);
        return fallbackBuffer.Slice(0, sb.Length);
      }
      return sb.ToString().AsSpan();
    } finally {
      sb.Dispose();
    }
  }

  public ReadOnlySpan<char> ReadUpToAndPastTerminatorSpan(
      char terminator,
      Span<char> fallbackBuffer) {
    if (this.TryReadUpToCharDirect_(terminator, true, out var direct)) {
      return direct;
    }

    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.ReadUpToCharSpan_(terminator, true, ref sb, out _);
      if (sb.Length <= fallbackBuffer.Length) {
        sb.AsSpan().CopyTo(fallbackBuffer);
        return fallbackBuffer.Slice(0, sb.Length);
      }
      return sb.ToString().AsSpan();
    } finally {
      sb.Dispose();
    }
  }

  public ReadOnlySpan<char> ReadUpToStartOfTerminatorSpan(
      ReadOnlySpan<char> terminators,
      Span<char> fallbackBuffer) {
    if (this.TryReadUpToAnyCharDirect_(terminators, false, out var direct)) {
      return direct;
    }

    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.ReadUpToAnyCharSpan_(terminators, false, ref sb, out _);
      if (sb.Length <= fallbackBuffer.Length) {
        sb.AsSpan().CopyTo(fallbackBuffer);
        return fallbackBuffer.Slice(0, sb.Length);
      }
      return sb.ToString().AsSpan();
    } finally {
      sb.Dispose();
    }
  }

  public ReadOnlySpan<char> ReadUpToAndPastTerminatorSpan(
      ReadOnlySpan<char> terminators,
      Span<char> fallbackBuffer) {
    if (this.TryReadUpToAnyCharDirect_(terminators, true, out var direct)) {
      return direct;
    }

    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.ReadUpToAnyCharSpan_(terminators, true, ref sb, out _);
      if (sb.Length <= fallbackBuffer.Length) {
        sb.AsSpan().CopyTo(fallbackBuffer);
        return fallbackBuffer.Slice(0, sb.Length);
      }
      return sb.ToString().AsSpan();
    } finally {
      sb.Dispose();
    }
  }

  public ReadOnlySpan<char> ReadWordSpan(Span<char> fallbackBuffer) {
    this.SkipManyIfPresent(TextReaderConstants.WHITESPACE_CHARS);
    if (this.TryReadUpToAnyStringDirect_(
            TextReaderExtensions.WORD_TERMINATORS,
            false,
            out var direct)) {
      return direct;
    }

    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.ReadUpToAnyStringSpan_(
          TextReaderExtensions.WORD_TERMINATORS,
          false,
          ref sb,
          out _);
      if (sb.Length <= fallbackBuffer.Length) {
        sb.AsSpan().CopyTo(fallbackBuffer);
        return fallbackBuffer.Slice(0, sb.Length);
      }
      return sb.ToString().AsSpan();
    } finally {
      sb.Dispose();
    }
  }

  public bool TryReadUpToStartOfTerminator(
      char terminator,
      Span<char> destination,
      out int charsWritten) {
    var savedPos = this.PositionInternal_;
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var span = this.ReadUpToCharSpan_(terminator, false, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      if (span.Length > destination.Length) {
        this.Position = savedPos;
        charsWritten = 0;
        return false;
      }
      span.CopyTo(destination);
      charsWritten = span.Length;
      return true;
    } finally {
      sb.Dispose();
    }
  }

  public bool TryReadUpToStartOfTerminator(
      ReadOnlySpan<char> terminators,
      Span<char> destination,
      out int charsWritten) {
    var savedPos = this.PositionInternal_;
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var span = this.ReadUpToAnyCharSpan_(terminators, false, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      if (span.Length > destination.Length) {
        this.Position = savedPos;
        charsWritten = 0;
        return false;
      }
      span.CopyTo(destination);
      charsWritten = span.Length;
      return true;
    } finally {
      sb.Dispose();
    }
  }

  public bool TryReadWord(Span<char> destination, out int charsWritten) {
    var savedPos = this.PositionInternal_;
    this.SkipManyIfPresent(TextReaderConstants.WHITESPACE_CHARS);
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var span = this.ReadUpToAnyStringSpan_(
              TextReaderExtensions.WORD_TERMINATORS,
              false,
              ref sb,
              out var direct)
          ? direct
          : sb.AsSpan();
      if (span.Length > destination.Length) {
        this.Position = savedPos;
        charsWritten = 0;
        return false;
      }
      span.CopyTo(destination);
      charsWritten = span.Length;
      return true;
    } finally {
      sb.Dispose();
    }
  }

  public static TextSpanSplitEnumerator SplitSpan(
      ReadOnlySpan<char> section,
      char separator)
    => new(section, separator);

  public ref struct TextSpanSplitEnumerator {
    private readonly ReadOnlySpan<char> section_;
    private readonly char separator_;
    private int start_;
    private bool done_;

    internal TextSpanSplitEnumerator(ReadOnlySpan<char> section, char separator) {
      this.section_ = section;
      this.separator_ = separator;
      this.start_ = 0;
      this.done_ = section.IsEmpty;
      this.Current = default;
    }

    public ReadOnlySpan<char> Current { get; private set; }

    public TextSpanSplitEnumerator GetEnumerator() => this;

    public bool MoveNext() {
      if (this.done_) {
        return false;
      }

      var slice = this.section_.Slice(this.start_);
      var rel = slice.IndexOf(this.separator_);
      if (rel < 0) {
        this.Current = slice;
        this.done_ = true;
      } else {
        this.Current = slice.Slice(0, rel);
        this.start_ += rel + 1;
      }

      return true;
    }
  }
}
