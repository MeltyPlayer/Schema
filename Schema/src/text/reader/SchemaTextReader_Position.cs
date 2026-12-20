using System;
using System.Runtime.CompilerServices;


namespace schema.text.reader;

public partial class SchemaTextReader {
  private long cachedLinePos_ = -1;
  private int cachedLineNumber_;
  private int cachedIndexInLine_;

  public int TabWidth { get; private set; } = 4;

  public int LineNumber {
    get {
      this.EnsureLineAndColumn_();
      return this.cachedLineNumber_;
    }
  }

  public int IndexInLine {
    get {
      this.EnsureLineAndColumn_();
      return this.cachedIndexInLine_;
    }
  }

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Position;
    set {
      var target = Math.Max(0L, Math.Min(value, this.Length));
      if (target < this.cachedLinePos_) {
        this.cachedLinePos_ = -1;
      }
      this.impl_.SeekBytePosition(target);
    }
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
  private void EnsureLineAndColumn_() {
    var current = this.impl_.Position;
    if (this.cachedLinePos_ == current) {
      return;
    }
    this.EnsureLineAndColumnSlow_(current);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void EnsureLineAndColumnSlow_(long current) {
    if (current == 0) {
      this.cachedLinePos_ = 0;
      this.cachedLineNumber_ = 0;
      this.cachedIndexInLine_ = 0;
      return;
    }

    long startPos;
    int line;
    int col;
    if (this.cachedLinePos_ >= 0 && current >= this.cachedLinePos_) {
      startPos = this.cachedLinePos_;
      line = this.cachedLineNumber_;
      col = this.cachedIndexInLine_;
    } else {
      startPos = 0;
      line = 0;
      col = 0;
    }

    this.impl_.ComputeLineAndColumn(
        startPos,
        ref line,
        ref col,
        current,
        this.TabWidth);
    this.cachedLinePos_ = current;
    this.cachedLineNumber_ = line;
    this.cachedIndexInLine_ = col;
  }

  public void AdvanceIfTrue(Func<ITextReader, bool> handler) {
    var originalPosition = this.PositionInternal_;
    if (handler(this)) {
      return;
    }

    this.Position = originalPosition;
  }
}