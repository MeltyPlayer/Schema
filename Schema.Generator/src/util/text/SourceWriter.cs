using System;
using System.IO;


namespace schema.util.text;

public interface ISourceWriter : IDisposable {
  ISourceWriter Write(string text);
}

public sealed class SourceWriter(TextWriter impl) : ISourceWriter {
  private int indentLevel_;
  private bool hasIndentedOnCurrentLine_;
  private bool inVerbatimString_;

  ~SourceWriter() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    impl.Dispose();
  }

  public ISourceWriter Write(string text) {
    var lines = text.Split('\n');
    for (var i = 0; i < lines.Length; ++i) {
      var line = lines[i];
      var isLastLine = !(i < lines.Length - 1);

      if (isLastLine && line.Length == 0) {
        break;
      }

      CountBracesOutsideLiterals_(
          line,
          ref this.inVerbatimString_,
          out var openCount,
          out var closeCount);

      this.indentLevel_ -= closeCount;
      if (this.indentLevel_ < 0) {
        throw new Exception("Exited an extra block!");
      }

      if (!isLastLine) {
        this.TryToPrintIndent_();
        impl.WriteLine(line);
        this.hasIndentedOnCurrentLine_ = false;
      } else {
        this.TryToPrintIndent_();
        impl.Write(line);
      }

      this.indentLevel_ += openCount;
    }

    return this;
  }

  private static void CountBracesOutsideLiterals_(
      string text,
      ref bool inVerbatimString,
      out int openCount,
      out int closeCount) {
    openCount = 0;
    closeCount = 0;

    var inString = false;
    var inChar = false;
    var escaped = false;

    for (var i = 0; i < text.Length; ++i) {
      var c = text[i];

      if (inVerbatimString) {
        if (c == '"') {
          if (i + 1 < text.Length && text[i + 1] == '"') {
            ++i;
          } else {
            inVerbatimString = false;
          }
        }
        continue;
      }

      if (inString) {
        if (escaped) {
          escaped = false;
        } else if (c == '\\') {
          escaped = true;
        } else if (c == '"') {
          inString = false;
        }
        continue;
      }

      if (inChar) {
        if (escaped) {
          escaped = false;
        } else if (c == '\\') {
          escaped = true;
        } else if (c == '\'') {
          inChar = false;
        }
        continue;
      }

      if (c == '@' && i + 1 < text.Length && text[i + 1] == '"') {
        inVerbatimString = true;
        ++i;
      } else if (c == '"') {
        inString = true;
      } else if (c == '\'') {
        inChar = true;
      } else if (c == '{') {
        ++openCount;
      } else if (c == '}') {
        ++closeCount;
      }
    }
  }

  private void TryToPrintIndent_() {
    if (this.hasIndentedOnCurrentLine_) {
      return;
    }

    this.hasIndentedOnCurrentLine_ = true;
    for (var i = 0; i < this.indentLevel_; ++i) {
      impl.Write("  ");
    }
  }
}