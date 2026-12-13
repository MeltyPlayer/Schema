using System;
using System.Text;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public bool Matches(string match) {
    if (this.Eof) {
      return false;
    }

    var originalLineNumber = this.LineNumber;
    var originalIndexInLine = this.IndexInLine;
    var originalPosition = this.PositionInternal_;

    var maxLength = match.Length;

    var readLength = Math.Min(maxLength, this.impl_.MaxRemainingChars);
    if (readLength < match.Length) {
      return false;
    }

    Span<char> peeked = stackalloc char[readLength];
    var charCount = this.impl_.ReadChars(peeked);
    peeked = peeked[..charCount];

    this.RestorePositionState_(
        originalLineNumber,
        originalIndexInLine,
        originalPosition);

    if (match.Length > peeked.Length) {
      return false;
    }

    for (var j = 0; j < match.Length; ++j) {
      if (match[j] != peeked[j]) {
        return false;
      }
    }

    this.Position = Math.Min(this.Length, this.Position + this.impl_.Encoding.GetByteCount(match));
    return true;
  }

  public string ReadUpToStartOfTerminator(string terminator) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);

    while (!this.Eof) {
      var originalLineNumber = this.LineNumber;
      var originalIndexInLine = this.IndexInLine;
      var originalPosition = this.PositionInternal_;

      if (this.Matches(terminator)) {
        this.RestorePositionState_(
            originalLineNumber,
            originalIndexInLine,
            originalPosition);
        break;
      }

      sb.Append(this.ReadChar());
    }

    return sb.ToString();
  }

  public string ReadUpToAndPastTerminator(string terminator) {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      this.ReadUpToAndPastTerminatorImpl_(ref sb, terminator);
      return sb.ToString();
    } finally {
      sb.Dispose();
    }
  }

  private void ReadUpToAndPastTerminatorImpl_(
      ref ValueStringBuilder sb,
      string terminator) {
    while (!this.Eof) {
      if (this.Matches(terminator)) {
        break;
      }

      sb.Append(this.ReadChar());
    }
  }

  public void SkipUpToStartOfTerminator(string terminator) {
    while (!this.Eof) {
      var originalLineNumber = this.LineNumber;
      var originalIndexInLine = this.IndexInLine;
      var originalPosition = this.PositionInternal_;

      if (this.Matches(terminator)) {
        this.RestorePositionState_(
            originalLineNumber,
            originalIndexInLine,
            originalPosition);
        break;
      }

      if (this.Eof) {
        break;
      }

      this.ReadChar();
    }
  }

  public void SkipUpToAndPastTerminator(string terminator) {
    while (!this.Eof) {
      if (this.Matches(terminator)) {
        break;
      }

      if (this.Eof) {
        break;
      }

      this.ReadChar();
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
    while (!this.Eof && this.Matches(match)) { }
  }

  public void SkipOnceIfPresent(string match) => this.Matches(match);
}