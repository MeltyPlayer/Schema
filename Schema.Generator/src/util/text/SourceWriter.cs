using System;
using System.IO;


namespace schema.util.text;

public interface ISourceWriter : IDisposable {
  ISourceWriter Write(string text);
  ISourceWriter EnterBlock(string prefix = "");
  ISourceWriter ExitBlock(string suffix = "");
}

public sealed class SourceWriter(TextWriter impl) : ISourceWriter {
  private int indentLevel_;
  private bool hasIndentedOnCurrentLine_;

  ~SourceWriter() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    impl.Dispose();
  }

  public ISourceWriter EnterBlock(string prefix = "") {
    if (prefix.Length > 0) {
      this.Write(prefix);
      this.Write(" ");
    }

    this.Write("{\n");
    ++this.indentLevel_;
    return this;
  }

  public ISourceWriter ExitBlock(string suffix = "") {
    if (--this.indentLevel_ < 0) {
      throw new Exception("Exited an extra block!");
    }

    this.Write("}");
    if (suffix.Length > 0) {
      this.Write(suffix);
    }

    return this.Write("\n");
  }

  public ISourceWriter Write(string text) {
    var lines = text.Split('\n');
    for (var i = 0; i < lines.Length; ++i) {
      var line = lines[i];
      var isLastLine = !(i < lines.Length - 1);

      if (isLastLine && line.Length == 0) {
        break;
      }

      if (!isLastLine) {
        this.TryToPrintIndent_();
        impl.WriteLine(line);
        this.hasIndentedOnCurrentLine_ = false;
      } else {
        this.TryToPrintIndent_();
        impl.Write(line);
      }
    }

    return this;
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