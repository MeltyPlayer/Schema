using System;
using System.IO;
using System.Runtime.CompilerServices;


namespace schema.text.writer;

public interface IIndentable {
  int CurrentIndentAmount { get; }
  void EnterBlockAndIndent();
  void ExitBlockAndOutdent();
}

public interface IIndentedStreamWriter : ITextStream, IIndentable {
  void WriteChar(char c);
  void WriteChars(ReadOnlySpan<char> chars);
  void WriteChars(ReadOnlySpan<char> chars, string separator);

  void WriteString(string s);
  void WriteStrings(ReadOnlySpan<string> strings, string separator);
}

// TODO: Support other than just ASCII
public class IndentedStreamWriter : IIndentedStreamWriter {
  private const int BUFFER_CAP_ = 512;
  private readonly Stream impl_;
#if !NET8_0_OR_GREATER
  private readonly byte[] scratchBuf_ = new byte[BUFFER_CAP_];
#endif

  public IndentedStreamWriter(Stream impl, int tabWidth) {
    if (impl == null) {
      throw new ArgumentNullException(nameof(impl));
    }

    if (tabWidth <= 0) {
      throw new ArgumentOutOfRangeException(
          nameof(tabWidth),
          "Tab width must be positive.");
    }

    this.impl_ = impl;
    this.TabWidth = tabWidth;
  }

  public int TabWidth { get; }
  public const bool CONVERT_TABS_TO_SPACES = false;

  public int LineNumber { get; private set; }
  public int IndexInLine { get; private set; }
  public int CurrentIndentAmount { get; private set; } = 0;

  public void EnterBlockAndIndent() {
    this.CurrentIndentAmount++;
    this.WriteNewlineWithIndent_();
  }

  public void ExitBlockAndOutdent() {
    if (this.CurrentIndentAmount <= 0) {
      throw new InvalidOperationException(
          "Cannot outdent below 0.");
    }

    this.CurrentIndentAmount--;
    this.WriteNewlineWithIndent_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void WriteSpan_(ReadOnlySpan<byte> bytes) {
    if (bytes.IsEmpty) {
      return;
    }

#if NET8_0_OR_GREATER
    this.impl_.Write(bytes);
#else
    var offset = 0;
    while (offset < bytes.Length) {
      var chunk = Math.Min(BUFFER_CAP_, bytes.Length - offset);
      bytes.Slice(offset, chunk).CopyTo(this.scratchBuf_);
      this.impl_.Write(this.scratchBuf_, 0, chunk);
      offset += chunk;
    }
#endif
  }

  private void WriteNewlineWithIndent_() {
    ++this.LineNumber;
    this.IndexInLine = this.TabWidth * this.CurrentIndentAmount;

    var indentCount = CONVERT_TABS_TO_SPACES
        ? this.IndexInLine
        : this.CurrentIndentAmount;
    if (indentCount == 0) {
      this.impl_.WriteByte((byte) '\n');
      return;
    }

    var totalBytes = 1 + indentCount;
    Span<byte> buf = totalBytes <= 128
        ? stackalloc byte[totalBytes]
        : new byte[totalBytes];
    buf[0] = (byte) '\n';
    var fillByte = CONVERT_TABS_TO_SPACES ? (byte) ' ' : (byte) '\t';
    buf.Slice(1).Fill(fillByte);
    this.WriteSpan_(buf);
  }

  public void WriteChar(char c) {
    if (c == '\n') {
      this.WriteNewlineWithIndent_();
    } else if (c == '\t') {
      var remainingTabAmount = this.TabWidth - (this.IndexInLine % this.TabWidth);
      this.IndexInLine += remainingTabAmount;

      if (CONVERT_TABS_TO_SPACES) {
        Span<byte> buf = remainingTabAmount <= 64
            ? stackalloc byte[remainingTabAmount]
            : new byte[remainingTabAmount];
        buf.Fill((byte) ' ');
        this.WriteSpan_(buf);
      } else {
        this.impl_.WriteByte((byte) '\t');
      }
    } else {
      if (!char.IsControl(c)) {
        ++this.IndexInLine;
      }

      this.impl_.WriteByte(c > 0xFF ? (byte) '?' : (byte) c);
    }
  }

  public void WriteChars(ReadOnlySpan<char> chars) {
    if (chars.IsEmpty) {
      return;
    }

    Span<byte> buf = stackalloc byte[BUFFER_CAP_];
    var written = 0;
    this.AppendCharsBuffered_(chars, buf, ref written);
    this.FlushBuffer_(buf, ref written);
  }

  public void WriteChars(ReadOnlySpan<char> chars, string separator) {
    if (chars.IsEmpty) {
      return;
    }

    Span<byte> buf = stackalloc byte[BUFFER_CAP_];
    var written = 0;
    var sepSpan = separator.AsSpan();
    for (var i = 0; i < chars.Length; ++i) {
      if (i > 0 && !sepSpan.IsEmpty) {
        this.AppendCharsBuffered_(sepSpan, buf, ref written);
      }

      var c = chars[i];
      if (c is >= ' ' and <= '~') {
        if (written == buf.Length) {
          this.FlushBuffer_(buf, ref written);
        }
        buf[written++] = (byte) c;
        ++this.IndexInLine;
      } else {
        this.AppendSpecialOrByteBuffered_(c, buf, ref written);
      }
    }
    this.FlushBuffer_(buf, ref written);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteString(string s) => this.WriteChars(s.AsSpan());

  public void WriteStrings(ReadOnlySpan<string> strings, string separator) {
    if (strings.IsEmpty) {
      return;
    }

    Span<byte> buf = stackalloc byte[BUFFER_CAP_];
    var written = 0;
    var sepSpan = separator.AsSpan();
    for (var i = 0; i < strings.Length; ++i) {
      if (i > 0 && !sepSpan.IsEmpty) {
        this.AppendCharsBuffered_(sepSpan, buf, ref written);
      }

      this.AppendCharsBuffered_(strings[i].AsSpan(), buf, ref written);
    }
    this.FlushBuffer_(buf, ref written);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void FlushBuffer_(Span<byte> buf, ref int written) {
    if (written > 0) {
      this.WriteSpan_(buf.Slice(0, written));
      written = 0;
    }
  }

  private void AppendCharsBuffered_(
      ReadOnlySpan<char> chars,
      Span<byte> buf,
      ref int written) {
    for (var i = 0; i < chars.Length; ++i) {
      var c = chars[i];
      if (c is >= ' ' and <= '~') {
        if (written == buf.Length) {
          this.FlushBuffer_(buf, ref written);
        }
        buf[written++] = (byte) c;
        ++this.IndexInLine;
      } else {
        this.AppendSpecialOrByteBuffered_(c, buf, ref written);
      }
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void AppendSpecialOrByteBuffered_(
      char c,
      Span<byte> buf,
      ref int written) {
    if (c == '\n') {
      ++this.LineNumber;
      this.IndexInLine = this.TabWidth * this.CurrentIndentAmount;
      var indentCount = CONVERT_TABS_TO_SPACES
          ? this.IndexInLine
          : this.CurrentIndentAmount;
      var needed = 1 + indentCount;
      if (written + needed > buf.Length) {
        this.FlushBuffer_(buf, ref written);
      }

      if (needed <= buf.Length) {
        buf[written++] = (byte) '\n';
        var fill = CONVERT_TABS_TO_SPACES ? (byte) ' ' : (byte) '\t';
        buf.Slice(written, indentCount).Fill(fill);
        written += indentCount;
      } else {
        this.impl_.WriteByte((byte) '\n');
        Span<byte> extra = new byte[indentCount];
        extra.Fill(CONVERT_TABS_TO_SPACES ? (byte) ' ' : (byte) '\t');
        this.WriteSpan_(extra);
      }
      return;
    }

    if (c == '\t') {
      var remainingTabAmount = this.TabWidth - (this.IndexInLine % this.TabWidth);
      this.IndexInLine += remainingTabAmount;
      var needed = CONVERT_TABS_TO_SPACES ? remainingTabAmount : 1;
      if (written + needed > buf.Length) {
        this.FlushBuffer_(buf, ref written);
      }

#pragma warning disable CS0162
      if (CONVERT_TABS_TO_SPACES) {
        if (needed <= buf.Length) {
          buf.Slice(written, needed).Fill((byte) ' ');
          written += needed;
        } else {
          Span<byte> extra = new byte[needed];
          extra.Fill((byte) ' ');
          this.WriteSpan_(extra);
        }
      } else {
        buf[written++] = (byte) '\t';
      }
#pragma warning restore CS0162
      return;
    }

    if (!char.IsControl(c)) {
      ++this.IndexInLine;
    }

    if (written == buf.Length) {
      this.FlushBuffer_(buf, ref written);
    }
    buf[written++] = c > 0xFF ? (byte) '?' : (byte) c;
  }
}
