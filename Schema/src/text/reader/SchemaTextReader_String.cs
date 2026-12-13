using System;
using System.Linq;
using System.Text;

using schema.util.asserts;
using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public void AssertChar(char expectedValue)
    => Asserts.Equal(expectedValue, this.ReadChar());

  public char[] ReadChars(long count) {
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

  public void AssertString(string expectedValue)
    => Asserts.Equal(expectedValue, this.ReadString(expectedValue.Length));

  public string ReadString(long count) {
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
    var match = this.ReadUpToAndPastTerminator(terminator);
    return match.Length == 0
        ? Array.Empty<string>()
        : match.SplitViaChar(separator, true).ToArray();
  }

  public string[] ReadStrings(string separator, string terminator) {
    var match = this.ReadUpToAndPastTerminator(terminator);
    return match.Length == 0
        ? Array.Empty<string>()
        : match.SplitViaString(separator, true).ToArray();
  }

  public string[] ReadStrings(ReadOnlySpan<char> separators,
                              ReadOnlySpan<char> terminators) {
    var match = this.ReadUpToAndPastTerminator(terminators);
    return match.Length == 0
        ? Array.Empty<string>()
        : match.SplitViaChar(separators, true).ToArray();
  }

  public string[] ReadStrings(ReadOnlySpan<string> separators,
                              ReadOnlySpan<string> terminators) {
    var match = this.ReadUpToAndPastTerminator(terminators);
    return match.Length == 0
        ? Array.Empty<string>()
        : match.SplitViaString(separators, true).ToArray();
  }

  public string ReadLine()
    => this.ReadUpToAndPastTerminator(TextReaderConstants.NEWLINE_STRINGS);
}