using System.Text;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public bool Matches(char match) => this.PeekCharAndProgressIfEqualTo_(match);

  public string ReadUpToStartOfTerminator(char terminator) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);

    while (!this.Eof) {
      var originalLineNumber = this.LineNumber;
      var originalIndexInLine = this.IndexInLine;
      var originalPosition = this.PositionInternal_;

      if (this.PeekCharAndProgressIfNotEqualTo_(terminator, out var peeked)) {
        sb.Append(peeked);
      } else {
        this.RestorePositionState_(
            originalLineNumber,
            originalIndexInLine,
            originalPosition);
        break;
      }
    }

    return sb.ToString();
  }

  public string ReadUpToAndPastTerminator(char terminator) {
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
      char terminator) {
    while (!this.Eof) {
      if (this.PeekCharAndProgressIfNotEqualTo_(terminator, out var peeked)) {
        sb.Append(peeked);
      } else {
        this.ReadChar();
        break;
      }
    }
  }

  public void SkipUpToStartOfTerminator(char terminator) {
    while (!this.Eof) {
      var originalLineNumber = this.LineNumber;
      var originalIndexInLine = this.IndexInLine;
      var originalPosition = this.PositionInternal_;

      if (this.PeekCharAndProgressIfNotEqualTo_(terminator, out _)) {
        continue;
      }

      this.RestorePositionState_(
          originalLineNumber,
          originalIndexInLine,
          originalPosition);
      break;
    }
  }

  public void SkipUpToAndPastTerminator(char terminator) {
    while (!this.Eof) {
      if (this.PeekCharAndProgressIfNotEqualTo_(terminator, out _)) {
        continue;
      }

      this.ReadChar();
      break;
    }
  }

  public string ReadWhile(char matches) {
    using var sb = new ValueStringBuilder(stackalloc char[256]);

    while (!this.Eof && this.Matches(matches)) {
      sb.Append(matches);
    }

    return sb.ToString();
  }

  public void SkipManyIfPresent(char matches) {
    while (!this.Eof && this.Matches(matches)) { }
  }

  public void SkipOnceIfPresent(char matches) => this.Matches(matches);
}