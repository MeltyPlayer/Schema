using System;
using System.Runtime.CompilerServices;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char ReadChar() {
    var c = this.impl_.ReadChar();
    this.IncrementLineIndicesForChar_(c);
    return c;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadChar(out char c) {
    if (this.impl_.TryReadChar(out c)) {
      this.IncrementLineIndicesForChar_(c);
      return true;
    }

    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void ConsumeWindowChars_(ReadOnlySpan<char> slice) {
    this.impl_.AdvanceChars(slice.Length);
    this.IncrementLineIndicesForSpan_(slice);
  }
}