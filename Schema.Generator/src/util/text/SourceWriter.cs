using System;
using System.IO;


namespace schema.util.text;

public interface ISourceWriter : IDisposable {
  ISourceWriter Write(string text);
  ISourceWriter WriteLine(string text);
  ISourceWriter WriteLine();
  ISourceWriter EnterBlock(string prefix = "");
  ISourceWriter ExitBlock(string suffix = "");
}

public sealed class SourceWriter(TextWriter impl) : ISourceWriter {
  private static readonly string[] INDENT_STRINGS_ = [
      "",
      "  ",
      "    ",
      "      ",
      "        ",
      "          ",
      "            ",
      "              ",
      "                ",
  ];

  private int indentLevel_;
  private bool hasIndentedOnCurrentLine_;
  private char[]? scratchChars_;

  public void Dispose() => impl.Dispose();

  public ISourceWriter EnterBlock(string prefix = "") {
    if (prefix.Length > 0) {
      if (prefix.IndexOf('\n') < 0) {
        this.TryToPrintIndent_();
        impl.Write(prefix);
        impl.WriteLine(" {");
        this.hasIndentedOnCurrentLine_ = false;
        ++this.indentLevel_;
        return this;
      }

      this.Write(prefix);
      this.TryToPrintIndent_();
      impl.WriteLine(" {");
      this.hasIndentedOnCurrentLine_ = false;
      ++this.indentLevel_;
      return this;
    }

    this.TryToPrintIndent_();
    impl.WriteLine("{");
    this.hasIndentedOnCurrentLine_ = false;
    ++this.indentLevel_;
    return this;
  }

  public ISourceWriter ExitBlock(string suffix = "") {
    if (--this.indentLevel_ < 0) {
      throw new Exception("Exited an extra block!");
    }

    this.TryToPrintIndent_();
    impl.Write("}");
    if (suffix.Length > 0) {
      this.Write(suffix);
    }

    impl.WriteLine();
    this.hasIndentedOnCurrentLine_ = false;
    return this;
  }

  public ISourceWriter WriteLine(string text) {
    if (text.Length == 0) {
      return this.WriteLine();
    }

    if (text.IndexOf('\n') < 0) {
      this.TryToPrintIndent_();
      impl.WriteLine(text);
      this.hasIndentedOnCurrentLine_ = false;
      return this;
    }

    this.Write(text);
    this.TryToPrintIndent_();
    impl.WriteLine();
    this.hasIndentedOnCurrentLine_ = false;
    return this;
  }

  public ISourceWriter WriteLine() {
    this.TryToPrintIndent_();
    impl.WriteLine();
    this.hasIndentedOnCurrentLine_ = false;
    return this;
  }

  public ISourceWriter Write(string text) {
    if (text.Length == 0) {
      return this;
    }

    var nl = text.IndexOf('\n');
    if (nl < 0) {
      this.TryToPrintIndent_();
      impl.Write(text);
      return this;
    }

    var pos = 0;
    while (nl >= 0) {
      var segLen = nl - pos;
      this.TryToPrintIndent_();
      if (segLen > 0) {
        this.WriteSubstring_(text, pos, segLen);
      }
      impl.WriteLine();
      this.hasIndentedOnCurrentLine_ = false;
      pos = nl + 1;
      if (pos >= text.Length) {
        return this;
      }

      nl = text.IndexOf('\n', pos);
    }

    var tailLen = text.Length - pos;
    if (tailLen > 0) {
      this.TryToPrintIndent_();
      this.WriteSubstring_(text, pos, tailLen);
    }

    return this;
  }

  private void WriteSubstring_(string text, int start, int length) {
    var buf = this.scratchChars_;
    if (buf == null || buf.Length < length) {
      buf = new char[Math.Max(128, length)];
      this.scratchChars_ = buf;
    }

    text.CopyTo(start, buf, 0, length);
    impl.Write(buf, 0, length);
  }

  private void TryToPrintIndent_() {
    if (this.hasIndentedOnCurrentLine_) {
      return;
    }

    this.hasIndentedOnCurrentLine_ = true;
    var level = this.indentLevel_;
    if ((uint) level < (uint) INDENT_STRINGS_.Length) {
      if (level > 0) {
        impl.Write(INDENT_STRINGS_[level]);
      }
      return;
    }

    for (var i = 0; i < level; ++i) {
      impl.Write("  ");
    }
  }
}