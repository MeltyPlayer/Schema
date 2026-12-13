using System;
using System.Runtime.CompilerServices;


namespace schema.text.reader;

public partial class SchemaTextReader {
  public int TabWidth { get; } = 4;
  public int LineNumber { get; private set; }
  public int IndexInLine { get; private set; }

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Position;
    set {
      var target = Math.Max(0L, Math.Min(value, this.Length));
      var current = this.impl_.Position;
      if (target == current) {
        return;
      }

      if (target < current) {
        this.IndexInLine = 0;
        this.LineNumber = 0;
        this.impl_.SeekBytePosition(0);
      }

      while (this.impl_.Position < target) {
        var window = this.impl_.EnsureWindow();
        if (window.IsEmpty) {
          break;
        }

        // Advance one char at a time only near target; otherwise track in bulk.
        var posBefore = this.impl_.Position;
        var windowSpan = window;
        var charsToStep = 0;
        if (this.EncodingFixedByteStrideOrZero_() is var stride and > 0) {
          var remainingBytes = target - posBefore;
          charsToStep = (int) Math.Min(
              (remainingBytes + stride - 1) / stride,
              windowSpan.Length);
          if (charsToStep > 0) {
            var slice = windowSpan.Slice(0, charsToStep);
            this.impl_.AdvanceChars(charsToStep);
            this.IncrementLineIndicesForSpan_(slice);
            continue;
          }
        }

        this.ReadChar();
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private int EncodingFixedByteStrideOrZero_() {
    var enc = this.impl_.Encoding;
    if (enc.IsSingleByte) {
      return 1;
    }

    return enc.CodePage is 1200 or 1201 ? 2 : 0;
  }

  private long PositionInternal_ {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Position;
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Length;
  }

  public bool Eof {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Eof;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void IncrementLineIndicesForChar_(char c) {
    if (c == '\n') {
      this.IndexInLine = 0;
      ++this.LineNumber;
    } else if (c == '\t') {
      var remainderToNextTabPosition = this.IndexInLine % this.TabWidth;
      this.IndexInLine += this.TabWidth - remainderToNextTabPosition;
    } else if (!char.IsControl(c)) {
      ++this.IndexInLine;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void IncrementLineIndicesForSpan_(ReadOnlySpan<char> span) {
    if (span.IsEmpty) {
      return;
    }

#if NET8_0_OR_GREATER
    var firstCtrl = span.IndexOfAny(TextReaderConstants.CONTROL_SEARCH_VALUES);
    if (firstCtrl < 0) {
      this.IndexInLine += span.Length;
      return;
    }

    var idx = 0;
    while (idx < span.Length) {
      var relCtrl = span.Slice(idx)
                        .IndexOfAny(TextReaderConstants.CONTROL_SEARCH_VALUES);
      if (relCtrl < 0) {
        this.IndexInLine += span.Length - idx;
        return;
      }

      this.IndexInLine += relCtrl;
      var c = span[idx + relCtrl];
      if (c == '\n') {
        this.IndexInLine = 0;
        ++this.LineNumber;
      } else if (c == '\t') {
        var rem = this.IndexInLine % this.TabWidth;
        this.IndexInLine += this.TabWidth - rem;
      }
      idx += relCtrl + 1;
    }
#else
    for (var i = 0; i < span.Length; ++i) {
      this.IncrementLineIndicesForChar_(span[i]);
    }
#endif
  }

  public void AdvanceIfTrue(Func<ITextReader, bool> handler) {
    var originalLineNumber = this.LineNumber;
    var originalIndexInLine = this.IndexInLine;
    var originalPosition = this.PositionInternal_;

    if (handler(this)) {
      return;
    }

    this.RestorePositionState_(
        originalLineNumber,
        originalIndexInLine,
        originalPosition);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void RestorePositionState_(
      int lineNumber,
      int indexInLine,
      long position) {
    this.LineNumber = lineNumber;
    this.IndexInLine = indexInLine;
    this.impl_.SeekBytePosition(position);
  }
}