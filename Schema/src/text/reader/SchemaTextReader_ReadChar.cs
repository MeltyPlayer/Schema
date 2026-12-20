using System;
using System.Runtime.CompilerServices;

using schema.util.asserts;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char PeekChar() {
    Asserts.True(this.impl_.TryPeekChar(out var c), "Attempted to read past EOF.");
    return c;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekChar(out char c) => this.impl_.TryPeekChar(out c);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public char ReadChar() => this.impl_.ReadChar();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadChar(out char c) => this.impl_.TryReadChar(out c);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void ConsumeWindowChars_(ReadOnlySpan<char> slice)
    => this.impl_.AdvanceChars(slice.Length);
}